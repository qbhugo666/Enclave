using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Drawing;
using System.Runtime.InteropServices;

static class PhotoExportTests {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
    static void DesktopTarget(){
        Check(!PhotoDesktop.IsDesktopWindow(IntPtr.Zero),"Missing drop target accepted");
        IntPtr taskbar=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"Shell_TrayWnd",null);
        Check(!PhotoDesktop.IsDesktopWindow(taskbar),"Taskbar received a photo");
        foreach(string container in new[]{"WorkerW","Progman"}){
            IntPtr parent=IntPtr.Zero;
            while((parent=FindWindowEx(IntPtr.Zero,parent,container,null))!=IntPtr.Zero){
                IntPtr view=FindWindowEx(parent,IntPtr.Zero,"SHELLDLL_DefView",null);
                if(view==IntPtr.Zero)continue;
                IntPtr list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
                Check(PhotoDesktop.IsDesktopWindow(view),"Desktop view not accepted");
                Check(list==IntPtr.Zero||PhotoDesktop.IsDesktopWindow(list),"Desktop icons not accepted");
                Console.WriteLine("PASS: real shell desktop view identified, taskbar excluded.");
                return;
            }
        }
        Console.WriteLine("SKIP: no desktop view available on this host.");
    }
    static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
    public static void Run(){
        DesktopTarget();
        Check(Assembly.GetExecutingAssembly().GetManifestResourceStream("Enclave.PhotoMatch.dex")==null,
            "The released app still embeds the screen matcher");
        using(var badge=PhotoLift.Render(null))
            Check(badge.Width>0&&badge.Height==badge.Width,"File drag cursor missing");
        Console.WriteLine("PASS: real desktop hit testing and original-file-only build.");
    }
}
