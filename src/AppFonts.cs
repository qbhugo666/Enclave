using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Embedded, process-private font: no system installation and no startup network request.
static class AppFonts {
    static readonly PrivateFontCollection collection=new PrivateFontCollection();
    // The embedded resource is mapped from the executable. Keep its stream
    // alive until both font consumers are done with the borrowed pointer.
    static readonly UnmanagedMemoryStream fontResource;
    static readonly IntPtr gdiFont;
    static readonly FontFamily family;
    [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr data,uint size,IntPtr reserved,out uint count);
    [DllImport("gdi32.dll")] static extern bool RemoveFontMemResourceEx(IntPtr handle);
    static unsafe AppFonts() {
        fontResource=Assembly.GetExecutingAssembly().GetManifestResourceStream("Enclave.MiSans.ttf") as UnmanagedMemoryStream;
        if(fontResource==null||fontResource.Length==0)throw new InvalidOperationException("Bundled MiSans font is missing.");
        var memory=(IntPtr)fontResource.PositionPointer;
        int length=checked((int)fontResource.Length);
        uint count;gdiFont=AddFontMemResourceEx(memory,(uint)length,IntPtr.Zero,out count);
        collection.AddMemoryFont(memory,length);family=collection.Families[0];
        Application.ApplicationExit+=(s,e)=>{
            family.Dispose();collection.Dispose();
            if(gdiFont!=IntPtr.Zero)RemoveFontMemResourceEx(gdiFont);
            fontResource.Dispose();
        };
    }
    public static Font Create(float points){return new Font(family,points,FontStyle.Regular,GraphicsUnit.Point);}
}
