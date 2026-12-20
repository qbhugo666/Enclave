// GPL-3.0-only. The engine is the only writer to the phone. This class only
// proposes gestures from recent images of the confirmed wireless device.
using System.Security.Cryptography;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace IPhoneMirror.App;

internal sealed class EnclaveOneTap
{
    internal readonly record struct Point(double X, double Y);
    internal readonly record struct Gesture(Point From, Point To, string Step);
    internal sealed record Frame(byte[] Luma, int Width, int Height, long Stamp);
    enum Stage { Open, Controls, Picker, Chosen }
    // Session tag for disambiguation only, never a pairing credential. Avoid
    // glyphs that Windows OCR confuses with letters or drops at line ends.
    internal const string Digits = "2345689";
    internal readonly string Name = "Enclave " + RandomNumberGenerator.GetString(Digits,6);
    internal bool Done { get; private set; }
    internal string Reason { get; private set; } = "manual";
    Stage stage;
    Frame? current, last;
    long start, after, until;
    int width, height;
    Point? candidate;
    Task<(Frame frame, Point? row)>? reading;
    Task<OcrEngine?>? recognizer = Task.Run(() => {
        try { return OcrEngine.TryCreateFromUserProfileLanguages(); }
        catch { return null; }
    });

    // One latest grey frame, no queue, no phone content in telemetry or on disk.
    internal void Offer(byte[] bgra, int w, int h, bool unlocked)
    {
        if (!unlocked || w < 320 || w > 800 || h < w * 1.65 || h > w * 2.45) {
            Volatile.Write(ref current, null);
            return;
        }
        byte[] grey = new byte[w * h];
        for (int i = 0, j = 0; i < grey.Length; i++, j += 4)
            grey[i] = (byte)((bgra[j] + bgra[j + 1] * 2 + bgra[j + 2]) >> 2);
        Volatile.Write(ref current, new(grey,w,h,Environment.TickCount64));
    }

    internal bool Valid {
        get {
            var f = Volatile.Read(ref current);
            return f != null && f.Width == width && f.Height == height && Environment.TickCount64 - f.Stamp < 650;
        }
    }

    internal void Stop(string reason) {
        Done = true; Reason = reason;
        recognizer = null; reading = null; last = null;
        Volatile.Write(ref current,null);
    }
    internal void Sent() {
        // Reject frames captured before the end of the animation.
        after = Environment.TickCount64 + 185;
        until = after + (stage == Stage.Picker ? 3200 : 1800);
        candidate = null;
    }

    internal Gesture? Next()
    {
        long now = Environment.TickCount64;
        if (start == 0) { start = now; until = now + 1900; }
        if (Done || stage == Stage.Chosen) return null;
        var f = Volatile.Read(ref current);
        if (now > until || now - start > 6200) {
            Stop(stage == Stage.Picker ? "list" : stage == Stage.Controls ? "controls" : "manual");
            return null;
        }
        if (recognizer==null || !recognizer.IsCompleted) return null;
        if (recognizer.Result == null) { Stop("ocr"); return null; }
        if (f == null) {
            if (last != null) Stop("interrupted");
            return null;
        }
        if (width == 0) { width = f.Width; height = f.Height; }
        if (!Valid) { Stop("interrupted"); return null; }
        if (f.Stamp < after) return null;

        if (reading != null) {
            if (!reading.IsCompleted) return null;
            var result = reading.Result;
            reading = null;
            if (result.row is not Point row || now - result.frame.Stamp > 600 ||
                !UnchangedRow(result.frame, f, row)) candidate = null;
            else if (Stable(row)) {
                stage = Stage.Chosen;
                return new(row,row,"receiver");
            }
        }
        if (ReferenceEquals(last,f)) return null;
        last = f;
        if (stage == Stage.Picker) {
            // Never look for the receiver in normal app content.
            if (FindGlyph(f,true) is Point header)
                reading = ReadRow(f, header, recognizer.Result, Name);
            else candidate = null;
            return null;
        }
        if (HasControlCenter(f)) {
            stage = Stage.Controls;
            var p = FindGlyph(f,false);
            if (p == null) candidate = null;
            else if (Stable(p.Value)) {
                stage = Stage.Picker;
                return new(p.Value,p.Value,"mirror");
            }
            return null;
        }
        candidate = null;
        if (stage != Stage.Open) return null;
        if (FindGlyph(f,true) != null) { stage = Stage.Picker; return null; }
        stage = Stage.Controls;
        // Home-button iPhones use the bottom edge. Never retry a failed swipe.
        return height < width * 1.92
            ? new(new(.50,.998),new(.50,.67),"swipe")
            : new(new(.89,.002),new(.89,.30),"swipe");
    }

    bool Stable(Point p)
    {
        var old = candidate;
        candidate = p;
        return old is Point q && Math.Abs(p.X-q.X)<.012 && Math.Abs(p.Y-q.Y)<.006;
    }

    // Check the top-left plus and top-right power controls independently of
    // the mirror button. A lookalike in an app must not be enough to tap.
    internal static bool HasControlCenter(Frame f)
    {
        int w=f.Width;
        int Pixel(int x, int y) => f.Luma[y*w+x];
        for (int y=w*4/100; y<w*18/100; y++)
        for (int x=w*6/100; x<w*18/100; x++) {
            int v=Pixel(x,y), r=Math.Max(3,w/100);
            if (v<145 || Pixel(x-r,y)<v-35 || Pixel(x+r,y)<v-35 ||
                Pixel(x,y-r)<v-35 || Pixel(x,y+r)<v-35 ||
                Pixel(x+r,y+r)>v-42 || Pixel(x-r,y-r)>v-42 ||
                Pixel(x+r,y-r)>v-42 || Pixel(x-r,y+r)>v-42) continue;
            for (int py=y-r;py<=y+r;py++)
            for (int px=w*82/100;px<w*94/100;px++) {
                int stem=Pixel(px,py);
                if(stem<145 || Pixel(px,py-r)<stem-42 ||
                   Pixel(px-r,py-r/2)>stem-34 || Pixel(px+r,py-r/2)>stem-34) continue;
                for(int d=w*14/1000;d<=w*22/1000;d++)
                    if(Pixel(px-d,py)>stem-55 && Pixel(px+d,py)>stem-55 &&
                       Pixel(px,py+d)>stem-55 && Pixel(px,py+d/2)<stem-34) return true;
            }
        }
        return false;
    }

    // Two overlapping rounded screen outlines. Sample the four front edges,
    // the two dimmer rear edges and the empty interiors. Position is not fixed.
    internal static Point? FindGlyph(Frame frame, bool picker)
    {
        int w = frame.Width, h = frame.Height;
        byte[] a = frame.Luma;
        Point? match = null;
        int best = 0;
        for (int d = (int)(w*.055); d <= w*.108; d += Math.Max(1,d/24)) {
            int l=(int)Math.Round(d*.22), b=(int)Math.Round(d*.83), mid=(l+d)/2;
            int step=Math.Max(1,d/21);
            int startX=picker ? w/2-d/2-w/33 : w/20;
            int endX=picker ? w/2-d/2+w/33 : w-w/20-d;
            int maxY=picker ? h*63/100 : h-Math.Max(w/10,b+l/2);
            for (int y=w/4;y<maxY;y+=step)
            for (int x=startX;x<endX;x+=step) {
                int i=y*w+x;
                int bg=a[i+mid+w*((b+l)/2)];
                int fg=a[i+mid+w*l], delta=fg-bg;
                if(delta<48 || a[i+mid+w*b]<fg-40 ||
                    a[i+l+w*((b+l)/2)]<fg-40 || a[i+d+w*((b+l)/2)]<fg-40) continue;
                int score=0;
                for(int k=1;k<=5;k++) {
                    int xx=l+(d-l)*k/6, yy=l+(b-l)*k/6;
                    if(a[i+xx+w*l]>bg+delta*.62)score++;
                    if(a[i+xx+w*b]>bg+delta*.62)score++;
                    if(a[i+l+w*yy]>bg+delta*.62)score++;
                    if(a[i+d+w*yy]>bg+delta*.62)score++;
                    if(a[i+(d-l)*k/6]>bg+delta*.24)score++;
                    if(a[i+w*((b-l)*k/6)]>bg+delta*.24)score++;
                }
                if(score<27 || a[i+l/2+w*(l/2)]>bg+delta*.45 ||
                   a[i+mid+w*(l/2)]>bg+delta*.45 || a[i+l/2+w*(b/2)]>bg+delta*.45 ||
                   a[i+(l+l/2)+w*(b/2)]>bg+delta*.45 || a[i+mid+w*(b-l/2)]>bg+delta*.45 ||
                   a[i+mid+w*(b+l/2)]>bg+delta*.45) continue;
                var p=new Point((x+d*.5)/w,(y+b*.5)/h);
                if(match is Point last && (Math.Abs(p.X-last.X)>.025 || Math.Abs(p.Y-last.Y)>.015))
                    return null;
                if(score>best){best=score;match=p;}
            }
        }
        return match;
    }

    static bool UnchangedRow(Frame from,Frame to,Point p)
    {
        if(ReferenceEquals(from,to))return true;
        int w=from.Width, y=(int)(p.Y*from.Height);
        if(w!=to.Width || from.Height!=to.Height || y-w/24<0 || y+w/24>=from.Height)return false;
        int changed=0;
        for(int j=y-w/24;j<y+w/24;j+=2)
            for(int i=w/8;i<w*7/8;i+=2)
                if(Math.Abs(from.Luma[j*w+i]-to.Luma[j*w+i])>45 && ++changed>w/4)return false;
        return true;
    }

    internal static async Task<(Frame frame, Point? row)> ReadRow(Frame f, Point header, OcrEngine ocr, string name)
    {
        try {
            // Local OCR on the picker only. Match the whole session-specific
            // name twice, not a substring, a row index, or a saved position.
            int w=f.Width, h=f.Height;
            int top=(int)(header.Y*h)+w/8, bottom=Math.Min(h-w/14,top+w);
            if(bottom-top<w/9)return (f,null);
            using var writer=new DataWriter();
            writer.WriteBytes(f.Luma.AsSpan(top*w,(bottom-top)*w).ToArray());
            using var bitmap=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Gray8,w,bottom-top);
            var result=await ocr.RecognizeAsync(bitmap);
            Point? hit=null;
            foreach(var line in result.Lines) {
                var text=string.Concat(line.Text.Where(c=>!char.IsWhiteSpace(c)));
                if(!text.Equals(name.Replace(" ",""),StringComparison.OrdinalIgnoreCase) || line.Words.Count==0)continue;
                if(hit!=null)return (f,null);
                double left=line.Words.Min(v=>v.BoundingRect.Left), right=line.Words.Max(v=>v.BoundingRect.Right);
                double y=line.Words.Average(v=>v.BoundingRect.Top+v.BoundingRect.Height*.5)+top;
                if(left<w*.09 || left>w*.42 || right>w*.95 || y<header.Y*h+w*.14 || y>h-w*.09)return (f,null);
                hit=new Point((left+right)/(2*w),y/h);
            }
            return (f,hit);
        } catch {return (f,null);}
    }
}
