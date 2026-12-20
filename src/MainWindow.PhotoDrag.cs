using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

static class PhotoDesktop {
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flag);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    static string ClassName(IntPtr window){
        var text=new StringBuilder(64);Native.GetClassName(window,text,text.Capacity);return text.ToString();
    }
    internal static string DirectoryAt(Point screen) {
        return IsDesktopWindow(WindowFromPoint(screen))?Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory):null;
    }
    // Resolve the actual shell under the pointer. Never guess a destination
    // from coordinates outside the mirror (which may be a chat or taskbar).
    internal static bool IsDesktopWindow(IntPtr target) {
        IntPtr shell=GetShellWindow();
        if(target==IntPtr.Zero||shell==IntPtr.Zero)return false;
        uint pid,shellPid;Native.GetWindowThreadProcessId(target,out pid);Native.GetWindowThreadProcessId(shell,out shellPid);
        if(pid==0||pid!=shellPid)return false;
        string container=ClassName(GetAncestor(target,2)),child=ClassName(target);
        return (container=="Progman"||container=="WorkerW") &&
            (child=="SysListView32"||child=="SHELLDLL_DefView"||target==shell||child=="WorkerW");
    }
}
