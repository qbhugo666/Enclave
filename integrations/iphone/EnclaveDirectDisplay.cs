// GPL-3.0-only. One private local image channel per authenticated connection.
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IPhoneMirror.App;

internal sealed class EnclaveDirectDisplay : IDisposable
{
    const int MaxBytes = 24 * 1024 * 1024;
    internal readonly string Name = "EnclavePreview-" + Guid.NewGuid().ToString("N");
    readonly NamedPipeServerStream pipe;
    readonly nint view;
    internal volatile EnclaveOneTap? Assistant;
    internal static int AnalysisWidth(int sourceWidth) => Math.Min(sourceWidth,640);
    long lastFrame;
    long lockedAt;
    internal bool WaitingForUnlock => Interlocked.Read(ref lockedAt) != 0;
    internal bool ConfirmedLocked {
        get {
            long stamp = Interlocked.Read(ref lockedAt);
            return stamp != 0 && Environment.TickCount64 - stamp < 1500;
        }
    }
    // A uniform frame may be the privacy mask returned by the device.
    // Never turn a lock status or such a frame into an input surface.
    static bool HasContent(byte[] pixels, int length) {
        int first = pixels[0]+pixels[1]+pixels[2];
        for(int i=64;i<length;i+=64)
            if(Math.Abs(pixels[i]+pixels[i+1]+pixels[i+2]-first)>72)return true;
        return false;
    }
    internal bool Fresh {
        get {
            long stamp = Interlocked.Read(ref lastFrame);
            return stamp != 0 && Environment.TickCount64 - stamp < 3000;
        }
    }

    internal EnclaveDirectDisplay(nint target)
    {
        view = target;
        pipe = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, 256 * 1024, 0);
    }

    internal async Task ReceiveAsync(Action<int,int> sizeChanged, Action<int,long> sample, CancellationToken stop)
    {
        byte[] size = new byte[4];
        int width = 0, height = 0;
        int count = 0;
        long started = Environment.TickCount64;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(12000);
        await pipe.WaitForConnectionAsync(timeout.Token);
        while (true)
        {
            await pipe.ReadExactlyAsync(size, timeout.Token);
            int length = BinaryPrimitives.ReadInt32LittleEndian(size);
            bool unlocked = (length & (1 << 30)) != 0;
            bool locked = (length & (1 << 29)) != 0;
            length &= ~((1 << 30) | (1 << 29));
            if (locked && unlocked) throw new InvalidDataException();
            if (locked && length == 0) {
                Interlocked.Exchange(ref lockedAt, Environment.TickCount64);
                timeout.CancelAfter(5500);
                continue;
            }
            if (length < 33 || length > MaxBytes) throw new InvalidDataException();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(length);
            try
            {
                await pipe.ReadExactlyAsync(buffer.AsMemory(0, length), timeout.Token);
                int w = BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(16));
                int h = BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(20));
                if (!buffer.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ||
                    !buffer.AsSpan(12,4).SequenceEqual("IHDR"u8) ||
                    w < 1 || h < 1 || w > 8192 || h > 8192 || (long)w * h > 20000000)
                    throw new InvalidDataException();
                using var input = new MemoryStream(buffer, 0, length, false);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = input;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                // Keep analysis independent from desktop sizing, including
                // smaller source screens that already fit the analysis width.
                if (Assistant != null)
                    bitmap.DecodePixelWidth = AnalysisWidth(w);
                else if (view != 0 && GetClientRect(view, out var area) && area.Right > 32 && area.Right < w)
                    bitmap.DecodePixelWidth = Math.Min(w, Math.Max(480, area.Right));
                bitmap.EndInit();
                var bgra = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                int stride = bgra.PixelWidth * 4;
                var pixels = ArrayPool<byte>.Shared.Rent(stride * bgra.PixelHeight);
                try
                {
                    bgra.CopyPixels(pixels, stride, 0);
                    timeout.Token.ThrowIfCancellationRequested();
                    if (locked) Interlocked.Exchange(ref lockedAt, Environment.TickCount64);
                    if ((WaitingForUnlock && !locked && !unlocked) ||
                        ((WaitingForUnlock || (!unlocked && Assistant!=null)) &&
                         !HasContent(pixels,stride*bgra.PixelHeight))) {
                        Interlocked.Exchange(ref lastFrame,0);
                        continue;
                    }
                    if (view != 0) Draw(view, pixels, bgra.PixelWidth, bgra.PixelHeight);
                    Assistant?.Offer(pixels, bgra.PixelWidth, bgra.PixelHeight, unlocked);
                    if (unlocked) Interlocked.Exchange(ref lockedAt,0);
                }
                finally { ArrayPool<byte>.Shared.Return(pixels, clearArray: true); }
                Interlocked.Exchange(ref lastFrame, Environment.TickCount64);
                if (width != w || height != h) { width = w; height = h; sizeChanged(w, h); }
                long now = Environment.TickCount64;
                count++;
                if (now - started >= 5000) {
                    sample(count, now-started);
                    count = 0; started = now;
                }
                timeout.CancelAfter(5500);
            }
            finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
        }
    }

    // The existing disabled child covers the exact iOS input surface. New frames
    // redraw the entire child, including after a resize. There is no extra window.
    [StructLayout(LayoutKind.Sequential)] struct Bounds { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Header {
        public int Size,Width,Height;
        public short Planes,Depth;
        public int Compression,ImageSize,XPels,YPels,Used,Important;
    }
    [DllImport("user32.dll")] static extern bool GetClientRect(nint window,out Bounds area);
    [DllImport("user32.dll")] static extern nint GetDC(nint window);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint window,nint dc);
    [DllImport("gdi32.dll")] static extern int StretchDIBits(nint dc,int x,int y,int w,int h,
        int fromX,int fromY,int width,int height,byte[] pixels,ref Header info,uint usage,uint rop);
    static void Draw(nint view, byte[] pixels, int width, int height)
    {
        if (!GetClientRect(view, out var area)) throw new IOException();
        if (area.Right <= 0 || area.Bottom <= 0) return;
        var info = new Header {Size = 40, Width = width, Height = -height, Planes = 1, Depth = 32};
        var dc = GetDC(view);
        if (dc == 0) throw new IOException();
        try { StretchDIBits(dc,0,0,area.Right,area.Bottom,0,0,width,height,pixels,ref info,0,0x00CC0020); }
        finally { ReleaseDC(view,dc); }
    }
    public void Dispose() => pipe.Dispose();
}
