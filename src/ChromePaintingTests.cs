using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class ChromePaintingTests {
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run(MainWindow host,EdgeChrome chrome,Form input,Panel title,Panel video) {
        var outline=(ChromeOutline)typeof(EdgeChrome).GetField("outline",Fields).GetValue(chrome);
        var preferences=(Preferences)typeof(MainWindow).GetField("prefs",Fields).GetValue(host);
        var palette=typeof(MainWindow).GetMethod("ApplyPalette",Fields);
        Rectangle original=host.Bounds;bool dark=preferences.DarkMode;
        try {
            // Composition must stop at the short title strip, before the foreign SDL surface.
            const int Composited=0x02000000;
            if((Native.GetWindowLong(title.Handle,-20)&Composited)==0 || (Native.GetWindowLong(host.Handle,-20)&Composited)!=0 || (Native.GetWindowLong(video.Handle,-20)&Composited)!=0)
                throw new Exception("Title repaint buffering extends into the native video renderer or is missing");
            foreach(bool night in new[]{false,true}) {
                preferences.DarkMode=night;Theme.Dark=night;palette.Invoke(host,null);
                Color expected=night?Color.Black:Color.White;
                if(outline.Parent!=host || outline.BackColor!=expected || input.BackColor!=expected || Math.Abs(input.Opacity-1.0/255)>0.00001)
                    throw new Exception("Visible rim/input surface retains a contrasting shadow");
                foreach(var size in new[]{new Size(280,700),new Size(440,980),original.Size}) {
                    host.Size=size;
                    foreach(double reveal in new[]{0.0,0.25,0.5,0.75,1.0}) {
                        chrome.SetExpansion(reveal);CheckPhoneJoins(video,outline,reveal);CheckThinRim(host,chrome,outline,video);
                        var mask=outline.Region;chrome.Layout();
                        if(!ReferenceEquals(mask,outline.Region))throw new Exception("Idle layout repaints the outline mask");
                        using(var bitmap=new Bitmap(outline.Width,outline.Height)) {
                            outline.DrawToBitmap(bitmap,outline.ClientRectangle);
                            var edge=new Point(host.Width/2,chrome.VisibleBounds.Top);
                            if(bitmap.GetPixel(edge.X,edge.Y).ToArgb()!=expected.ToArgb())throw new Exception("Rim was painted in the wrong theme color");
                        }
                    }
                }
                CheckNativeJoinFrames(host,chrome,outline,video);
            }
            Rectangle stationary=outline.Bounds;int changes=0;
            EventHandler moved=(s,e)=>changes++;outline.LocationChanged+=moved;outline.SizeChanged+=moved;
            try {host.Location=new Point(host.Left+18,host.Top+12);}finally{outline.LocationChanged-=moved;outline.SizeChanged-=moved;}
            if(changes!=0 || outline.Bounds!=stationary)throw new Exception("Visible outline follows host movement in a second window");
            Console.WriteLine("PASS: white/black 1px rim and fixed phone joins across 30 size/reveal states, stable child outline, minimum-alpha resize input and title-only repaint composition.");
        } finally {host.Bounds=original;preferences.DarkMode=dark;Theme.Dark=dark;palette.Invoke(host,null);chrome.SetExpansion(1);}
    }
    static void CheckPhoneJoins(Panel video,ChromeOutline outline,double reveal) {
        for(int x=video.Width/4;x<video.Width*3/4;x++)
            foreach(int y in new[]{video.Top,video.Bottom-1})
                if(!outline.Region.IsVisible(x,y))
                    throw new Exception("Reveal exposed a phone edge pixel previously covered by the collapsed rim: "+x+","+y+" reveal="+reveal);
    }
    // A native child is painted via WM_PRINT, not Form.DrawToBitmap:
    // foreign video surfaces are otherwise absent from WinForms bitmap snapshots.
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(int extended,string name,string text,int style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);
    static void CheckNativeJoinFrames(MainWindow host,EdgeChrome chrome,ChromeOutline outline,Panel video) {
        foreach(bool light in new[]{true,false}) {
            IntPtr surface=CreateWindowEx(0,"STATIC","",0x40000000|(light?6:4),0,0,video.Width,video.Height,video.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if(surface==IntPtr.Zero)throw new Exception("Could not create native seam test surface");
            try {using(var content=new Bitmap(video.Width,video.Height)) {
                using(var graphics=Graphics.FromImage(content)) {
                    graphics.Clear(Color.Magenta);IntPtr dc=graphics.GetHdc();
                    try{Native.SendMessage(surface,0x317,dc,new IntPtr(12));}finally{graphics.ReleaseHdc(dc);}
                }
                int nativeColor=content.GetPixel(video.Width/2,video.Height/2).ToArgb();
                if(nativeColor==Color.Magenta.ToArgb())throw new Exception("Native test surface did not paint");
                if(content.GetPixel(video.Width/2,0).ToArgb()!=nativeColor || content.GetPixel(video.Width/2,video.Height-1).ToArgb()!=nativeColor)
                    throw new Exception("Native test surface did not paint its complete client area");
                chrome.SetExpansion(0);
                var baseline=new int[video.Width,2];
                for(int x=video.Width/4;x<video.Width*3/4;x++)for(int row=0;row<2;row++)
                    baseline[x,row]=VisiblePixel(host,video,outline,content,x,row==0?video.Top:video.Bottom-1);
                for(int frame=0;frame<=100;frame++) {
                    chrome.SetExpansion(frame/100.0);
                    for(int x=video.Width/4;x<video.Width*3/4;x++)for(int row=0;row<2;row++) {
                        int y=row==0?video.Top:video.Bottom-1,inner=row==0?y+1:y-1;
                        if(VisiblePixel(host,video,outline,content,x,y)!=baseline[x,row])
                            throw new Exception("Native phone join changed visible color during reveal");
                        if(VisiblePixel(host,video,outline,content,x,inner)!=nativeColor)
                            throw new Exception("Phone join guard covers more than one physical video row");
                    }
                }
            }} finally {DestroyWindow(surface);}
        }
        Console.WriteLine("PASS: 202 native light/dark surface frames retain the collapsed 1px phone joins without covering the next video row.");
    }
    static int VisiblePixel(MainWindow host,Panel video,ChromeOutline outline,Bitmap content,int x,int y) {
        if(outline.Region.IsVisible(x,y))return outline.BackColor.ToArgb();
        if(host.Region.IsVisible(x,y) && video.Region.IsVisible(x-video.Left,y-video.Top))return content.GetPixel(x-video.Left,y-video.Top).ToArgb();
        return host.BackColor.ToArgb();
    }
    static void CheckThinRim(MainWindow host,EdgeChrome chrome,ChromeOutline outline,Panel video) {
        if(outline.Bounds!=host.ClientRectangle)throw new Exception("Rim geometry lags behind the host");
        using(var outside=outline.Region.Clone())using(var graphics=host.CreateGraphics()) {
            outside.Exclude(host.Region);if(!outside.IsEmpty(graphics))throw new Exception("Rim paints outside the rounded silhouette");
        }
        // Sample complete rows and columns through straight sides and all corner transitions.
        Rectangle bounds=chrome.VisibleBounds;
        for(int x=0;x<host.Width;x+=Math.Max(1,host.Width/19))
            for(int y=bounds.Top;y<bounds.Bottom;y++)CheckPixel(host.Region,outline.Region,video,x,y);
        for(int y=bounds.Top;y<bounds.Bottom;y+=Math.Max(1,bounds.Height/23))
            for(int x=0;x<host.Width;x++)CheckPixel(host.Region,outline.Region,video,x,y);
    }
    static void CheckPixel(Region outer,Region rim,Panel video,int x,int y) {
        // GDI+ Region hit testing rounds half-pixel coordinates to the next
        // integer row; use physical pixel indexes for these 1px guards.
        int cx=x,cy=y;
        bool edge=outer.IsVisible(cx,cy) && (!outer.IsVisible(cx-1,cy)||!outer.IsVisible(cx+1,cy)||!outer.IsVisible(cx,cy-1)||!outer.IsVisible(cx,cy+1));
        bool join=outer.IsVisible(cx,cy) && (y==video.Top || y==video.Bottom-1) && video.Region.IsVisible(cx-video.Left,cy-video.Top);
        if(rim.IsVisible(cx,cy)!=(edge||join))throw new Exception("Rim/join has a gap or is thicker than one physical pixel");
    }
}
