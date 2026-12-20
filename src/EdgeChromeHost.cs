using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Reserve chrome once. Animation changes only the shared clip, never window geometry.
sealed class EdgeChrome : IDisposable {
    internal static int TopExtent {get{return UiMetrics.Px(44);}}
    internal static int BottomExtent {get{return UiMetrics.Px(52);}}
    sealed class HitRing : Form {
        public HitRing(){Text="飞地 Enclave · 外侧缩放边缘";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;BackColor=Theme.Outline;Opacity=1.0/255;}
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
    }
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flags);
    readonly MainWindow host;
    readonly Control top,bottom;
    readonly HitRing edge=new HitRing();
    readonly ChromeOutline outline=new ChromeOutline();
    readonly Timer clock=new Timer {Interval=16};
    readonly Stopwatch time=Stopwatch.StartNew();
    readonly Func<bool> menuOpen,navAllowed;
    Rectangle phone;
    long previous,seen=-1000;
    double progress;
    int topHeight,bottomHeight;
    bool busy,disposed,manipulating,bottomAllowed;
    Rectangle outlinedBounds,joinedPhone;
    public int ReservedHeight {get{return TopExtent+BottomExtent;}}
    public Rectangle PhoneBounds {get{return phone;}}
    internal Rectangle VisibleBounds {get{return new Rectangle(0,TopExtent-topHeight,phone.Width,phone.Height+topHeight+bottomHeight);}}
    public EdgeChrome(Form window,Control title,Control navigation,Func<bool> menuOpen,Func<bool> navAllowed) {
        host=(MainWindow)window;top=title;bottom=navigation;this.menuOpen=menuOpen;this.navAllowed=navAllowed;
        phone=host.Bounds;
        var area=Screen.FromControl(host).WorkingArea;
        if(phone.Height+ReservedHeight>area.Height-UiMetrics.Px(24) || phone.Width>area.Width-UiMetrics.Px(24)){
            var fit=ScreenFit.Calculate(area,(double)phone.Width/phone.Height,TopExtent,BottomExtent,UiMetrics.Scale);
            if(!fit.IsEmpty){host.MinimumSize=new Size(Math.Min(UiMetrics.Px(192),fit.Width),Math.Min(UiMetrics.Px(240),fit.Height));phone=new Rectangle(fit.Left,fit.Top+TopExtent,fit.Width,fit.Height-ReservedHeight);}
        }
        phone.X=Math.Max(area.Left,Math.Min(phone.X,area.Right-phone.Width));
        phone.Y=Math.Max(area.Top+TopExtent,Math.Min(phone.Y,area.Bottom-phone.Height-BottomExtent));
        top.Dock=bottom.Dock=DockStyle.None;
        host.Controls.Add(top);host.Controls.Add(bottom);top.BringToFront();bottom.BringToFront();
        host.Controls.Add(outline);outline.BringToFront();ApplyPalette();
        bool resizing=false;Point origin=Point.Empty;Rectangle initial=Rectangle.Empty;int direction=0;
        edge.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left || e.Button==MouseButtons.Right){resizing=manipulating=true;origin=edge.PointToScreen(e.Location);initial=host.Bounds;direction=EdgeAt(e.Location);edge.Capture=true;}};
        edge.MouseUp+=(s,e)=>{if(resizing)host.RecordResize(direction,initial.Size);resizing=manipulating=false;edge.Capture=false;};
        edge.MouseCaptureChanged+=(s,e)=>{if(!edge.Capture)resizing=manipulating=false;};
        edge.MouseMove+=(s,e)=>{
            edge.Cursor=CursorFor(EdgeAt(e.Location));if(!resizing)return;
            Point p=edge.PointToScreen(e.Location);int dx=p.X-origin.X,dy=p.Y-origin.Y;
            int l=initial.Left,t=initial.Top,r=initial.Right,b=initial.Bottom;
            if(direction==10||direction==13||direction==16)l+=dx;
            if(direction==11||direction==14||direction==17)r+=dx;
            if(direction==12||direction==13||direction==14)t+=dy;
            if(direction==15||direction==16||direction==17)b+=dy;
            host.ResizeFromEdge(direction,Rectangle.FromLTRB(l,t,r,b));
        };
        host.LocationChanged+=(s,e)=>Moved();host.SizeChanged+=(s,e)=>Layout();
        host.ResizeBegin+=(s,e)=>manipulating=true;host.ResizeEnd+=(s,e)=>manipulating=false;
        // Outside the Region, reserved space neither draws nor receives input.
        busy=true;
        try {host.Bounds=new Rectangle(phone.Left,phone.Top-TopExtent,phone.Width,phone.Height+ReservedHeight);}
        finally {busy=false;}
        clock.Tick+=(s,e)=>Tick();Layout();clock.Start();
    }
    void Moved(){if(busy||disposed)return;phone.Location=new Point(host.Left,host.Top+TopExtent);edge.Bounds=host.Bounds;}
    public void Layout(){
        if(busy||disposed)return;
        busy=true;host.SuspendLayout();
        try {
            phone=new Rectangle(host.Left,host.Top+TopExtent,host.ClientSize.Width,Math.Max(1,host.ClientSize.Height-ReservedHeight));
            top.SetBounds(0,0,phone.Width,TopExtent);bottom.SetBounds(0,TopExtent+phone.Height,phone.Width,BottomExtent);
            var viewport=new Rectangle(0,TopExtent,phone.Width,phone.Height);
            host.LayoutPhone(viewport);
            if(viewport!=joinedPhone) {
                using(var shape=host.PhoneRegion(phone.Size)??new Region(new Rectangle(Point.Empty,phone.Size)))outline.SetPhoneJoins(viewport,shape);
                joinedPhone=viewport;
            }
            edge.Bounds=host.Bounds;
            PaintOutline();
        } finally {host.ResumeLayout(false);busy=false;}
    }
    void PaintOutline(){
        top.Visible=topHeight>0;bottom.Visible=bottomHeight>0;
        Rectangle visible=VisibleBounds;
        if(visible==outlinedBounds)return;
        var old=host.Region;host.Region=host.OuterRegion(visible,phone.Size,progress);if(old!=null)old.Dispose();
        var ring=host.Region.Clone();
        using(var inner=ring.Clone())using(var matrix=new Matrix()) {
            inner.Translate(-visible.Left,-visible.Top);
            matrix.Scale(Math.Max(0.01f,(visible.Width-12f)/visible.Width),Math.Max(0.01f,(visible.Height-12f)/visible.Height));
            inner.Transform(matrix);inner.Translate(visible.Left+6,visible.Top+6);ring.Exclude(inner);
        }
        old=edge.Region;edge.Region=ring;if(old!=null)old.Dispose();
        outline.SetOutline(host.ClientSize,host.Region);
        outlinedBounds=visible;
    }
    public void ApplyPalette(){edge.BackColor=outline.BackColor=Theme.Outline;}
    public void UpdateShape(){outlinedBounds=joinedPhone=Rectangle.Empty;Layout();}
    int EdgeAt(Point p){
        Rectangle r=VisibleBounds;int c=Math.Max(20,Math.Min(r.Width,r.Height)/5);
        if(p.Y<r.Top+c && p.X<r.Left+c)return 13;if(p.Y<r.Top+c && p.X>=r.Right-c)return 14;
        if(p.Y>=r.Bottom-c && p.X<r.Left+c)return 16;if(p.Y>=r.Bottom-c && p.X>=r.Right-c)return 17;
        if(p.Y<r.Top+r.Height/4)return 12;if(p.Y>r.Top+r.Height*3/4)return 15;return p.X<r.Left+r.Width/2?10:11;
    }
    static Cursor CursorFor(int e){return e==13||e==17?Cursors.SizeNWSE:e==14||e==16?Cursors.SizeNESW:e==12||e==15?Cursors.SizeNS:Cursors.SizeWE;}
    void Tick(){
        long now=time.ElapsedMilliseconds;double delta=Math.Min(64,now-previous);previous=now;
        if(disposed)return;
        if(!host.Visible||host.WindowState==FormWindowState.Minimized){clock.Interval=200;edge.Hide();return;}
        if(!edge.Visible)edge.Show(host);
        Point p=Cursor.Position;IntPtr root=GetAncestor(WindowFromPoint(p),2);
        Advance(now,delta,p,root==host.Handle||root==edge.Handle,menuOpen());
    }
    internal void Advance(long now,double delta,Point p,bool own,bool keepOpen){
        // Activation stays anchored to the phone, not to an outline moving under the pointer.
        bool near=own && (p.Y<phone.Top+16||p.Y>=phone.Bottom-16);
        if(near||keepOpen||manipulating)seen=now;
        if(manipulating){clock.Interval=32;return;}
        double next=Math.Max(0,Math.Min(1,progress+(now-seen<450?1:-1)*delta/280));
        clock.Interval=(next>0 && next<1)?16:32;
        if(next==progress && navAllowed()==bottomAllowed)return;
        SetExpansion(next);
    }
    internal void SetExpansion(double value){
        progress=Math.Max(0,Math.Min(1,value));double eased=progress*progress*(3-2*progress);
        bottomAllowed=navAllowed();topHeight=(int)Math.Round(TopExtent*eased);bottomHeight=bottomAllowed?(int)Math.Round(BottomExtent*eased):0;
        if(!disposed)PaintOutline();
    }
    public void Dispose(){if(disposed)return;disposed=true;clock.Stop();clock.Dispose();edge.Dispose();outline.Dispose();}
}
