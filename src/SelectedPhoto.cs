using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class PhotoLift : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct IconInfo {
        public int IsIcon,HotX,HotY;
        public IntPtr Mask,ColorBitmap;
    }
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon,out IconInfo info);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref IconInfo info);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    readonly Control surface;
    readonly Cursor previous;
    readonly Cursor pointer;
    IntPtr owned;
    internal PhotoLift(Control surface,Bitmap preview){
        this.surface=surface;
        previous=surface.Cursor;
        using(var drawing=Render(preview)){
            var icon=drawing.GetHicon();
            try{
                IconInfo info;
                if(GetIconInfo(icon,out info)){
                    try{
                        info.IsIcon=0;
                        info.HotX=info.HotY=0;
                        owned=CreateIconIndirect(ref info);
                    }finally{
                        if(info.Mask!=IntPtr.Zero)DeleteObject(info.Mask);
                        if(info.ColorBitmap!=IntPtr.Zero)DeleteObject(info.ColorBitmap);
                    }
                }
            }finally{DestroyIcon(icon);}
        }
        pointer=owned==IntPtr.Zero?Cursors.Hand:new Cursor(owned);
        surface.Cursor=pointer;
        if(surface.Visible&&surface.Capture)Cursor.Current=pointer;
    }
    internal static Bitmap Render(Bitmap image){
        int side=Math.Min(208,UiMetrics.Px(106));
        int gap=side/4,d=side/5;
        var result=new Bitmap(side,side,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(result))
        using(var path=new GraphicsPath()){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            path.AddArc(gap,gap,d,d,180,90);path.AddArc(side-d-2,gap,d,d,270,90);
            path.AddArc(side-d-2,side-d-2,d,d,0,90);path.AddArc(gap,side-d-2,d,d,90,90);
            path.CloseFigure();
            g.SetClip(path);
            using(var fill=new SolidBrush(Theme.Surface))g.FillPath(fill,path);
            if(image!=null)g.DrawImage(image,gap,gap,side-gap,side-gap);
            else StandardIcons.Draw(g,"image",new RectangleF(side*.38f,side*.38f,side*.42f,side*.42f),Theme.Text);
            g.ResetClip();
            using(var edge=new Pen(Theme.Surface,2))g.DrawPath(edge,path);
            int arrow=gap-Math.Max(3,side/28);
            Cursors.Arrow.DrawStretched(g,new Rectangle(0,0,arrow,arrow));
        }
        return result;
    }
    public void Dispose(){
        if(!surface.IsDisposed&&surface.Cursor==pointer)surface.Cursor=previous;
        if(owned==IntPtr.Zero)return;
        if(Cursor.Current!=null&&Cursor.Current.Handle==owned)Cursor.Current=previous;
        pointer.Dispose();
        DestroyCursor(owned);
        owned=IntPtr.Zero;
    }
}
