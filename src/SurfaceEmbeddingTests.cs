using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class SurfaceEmbeddingTests {
    delegate IntPtr WindowProc(IntPtr window,uint message,IntPtr w,IntPtr l);
    static readonly WindowProc procedure=DefWindowProc;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct WindowClass {
        public uint style;public WindowProc procedure;public int classExtra,windowExtra;
        public IntPtr instance,icon,cursor,background;public string menu,name;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern ushort RegisterClass(ref WindowClass value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool UnregisterClass(string name,IntPtr instance);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(int extended,string name,string title,int style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run(MainWindow host) {
        string name="SDL_EnclaveRegression_"+Guid.NewGuid().ToString("N");
        IntPtr module=GetModuleHandle(null),surface=IntPtr.Zero,helper=IntPtr.Zero;
        var cls=new WindowClass {procedure=procedure,instance=module,name=name};
        if(RegisterClass(ref cls)==0)throw new Exception("Could not register regression window");
        var childField=typeof(MainWindow).GetField("child",Fields);
        var placedField=typeof(MainWindow).GetField("placedChild",Fields);
        try {
            helper=CreateWindowEx(0x08000080,name,"SDL helper",unchecked((int)0x80000000),-16000,-16000,100,100,IntPtr.Zero,IntPtr.Zero,module,IntPtr.Zero);
            surface=CreateWindowEx(0x08000080,name,Native.SurfaceTitle,unchecked((int)0x80000000),-16000,-16000,400,720,IntPtr.Zero,IntPtr.Zero,module,IntPtr.Zero);
            if(surface==IntPtr.Zero || helper==IntPtr.Zero)throw new Exception("Could not create regression windows");
            Native.ShowWindow(helper,4);
            int pid=Process.GetCurrentProcess().Id;
            if(Native.FindReadyMirrorWindow(pid)!=IntPtr.Zero)throw new Exception("A hidden, not-yet-framed SDL surface or unrelated helper was embedded");
            // Match scrcpy's order: set its initial bounds first, then show on first frame.
            Native.MoveWindow(surface,-16000,-16000,280,600,false);Native.ShowWindow(surface,4);
            if(Native.FindReadyMirrorWindow(pid)!=surface)throw new Exception("Ready surface was not identified by its exact title");
            var video=(Panel)typeof(MainWindow).GetField("video",Fields).GetValue(host);
            Native.SetWindowLong(surface,-16,0x40000000);Native.SetParent(surface,video.Handle);
            childField.SetValue(host,surface);placedField.SetValue(host,IntPtr.Zero);
            var fit=typeof(MainWindow).GetMethod("FitNativeVideo",Fields);
            fit.Invoke(host,new object[]{video.ClientSize});CheckBounds(surface,video);
            // A later SDL-side move must not bypass the frontend's placement cache.
            Native.MoveWindow(surface,-16000,-16000,200,300,false);
            fit.Invoke(host,new object[]{video.ClientSize});CheckBounds(surface,video);
            Console.WriteLine("PASS: hidden SDL startup race, exact surface selection and offscreen child-bounds recovery.");
        } finally {
            childField.SetValue(host,IntPtr.Zero);placedField.SetValue(host,IntPtr.Zero);
            if(surface!=IntPtr.Zero)DestroyWindow(surface);if(helper!=IntPtr.Zero)DestroyWindow(helper);
            UnregisterClass(name,module);
        }
    }
    static void CheckBounds(IntPtr surface,Control video) {
        Native.Rect actual;Rectangle expected=video.RectangleToScreen(video.ClientRectangle);
        if(!Native.GetWindowRect(surface,out actual) || actual.Left!=expected.Left || actual.Top!=expected.Top || actual.Right!=expected.Right || actual.Bottom!=expected.Bottom)
            throw new Exception("Embedded child escaped its phone viewport");
    }
}
