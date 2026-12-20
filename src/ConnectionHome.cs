using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// This is a page inside the existing phone viewport, never a separate window.
sealed class ConnectionHome : UserControl {
    static readonly Image brandMark=LoadBrandMark();
    static Image LoadBrandMark(){
        using(var stream=typeof(ConnectionHome).Assembly.GetManifestResourceStream("Enclave.BrandMark.png")){
            if(stream==null)return null;
            using(var image=Image.FromStream(stream))return new Bitmap(image);
        }
    }
    readonly Font brand=AppFonts.Create(18F),subtitle=AppFonts.Create(10F),hint=AppFonts.Create(9F);
    readonly Timer animation=new Timer {Interval=16};
    readonly Stopwatch motion=new Stopwatch();
    readonly Button cancel=new Button();
    internal readonly Button BackToPlatforms=new Button();
    readonly LinkLabel export=new LinkLabel();
    internal AndroidPairingPage Pairing {get;private set;}
    internal event Action<AndroidPairingPage> PairingCreated;
    internal readonly CheckBox AutoConnect=new CheckBox();
    internal readonly ConnectionRow Wired=new ConnectionRow(ConnectionMode.Usb),Wireless=new ConnectionRow(ConnectionMode.Wireless);
    float scale=1,progress;
    bool arranging;
    int groupTop,groupWidth,groupLeft,rowHeight;
    string error="";
    internal Rectangle ErrorBounds {get;private set;}
    internal Rectangle ExportBounds {get{return export.Bounds;}}
    internal Rectangle ConnectingBounds {get;private set;}
    internal Rectangle CancelBounds {get{return cancel.Bounds;}}
    internal string ErrorMessage {get{return error;}}
    public bool Connecting {get;private set;}
    public bool PairingActive {get;private set;}
    public PhonePlatform? Platform {get;private set;}
    public ConnectionMode? SelectedMode {get;private set;}
    public event EventHandler ConnectionChosen,SelectionCancelled,AutoConnectChanged,DiagnosticsRequested;
    int Px(float value){return (int)Math.Round(value*scale);}
    int HeaderHeight {get{return Math.Max(brand.Height+8,Px(40));}}
    int BrandMarkSpace {get{return brandMark!=null&&!Platform.HasValue&&error.Length==0?Px(46):0;}}
    public ConnectionHome(Preferences preferences) {
        Dock=DockStyle.Fill;BackColor=Theme.Surface;AccessibleName="选择连接方式";AutoScroll=true;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        Wired.TabIndex=0;Wireless.TabIndex=1;Controls.Add(Wired);Controls.Add(Wireless);
        AutoConnect.Text=AutoConnect.AccessibleName="下次自动连接";AutoConnect.Font=hint;AutoConnect.TabIndex=2;
        AutoConnect.Checked=preferences.AutoConnectLast;AutoConnect.ForeColor=Theme.Muted;AutoConnect.BackColor=Theme.Surface;
        AutoConnect.CheckedChanged+=(s,e)=>{var handler=AutoConnectChanged;if(handler!=null)handler(this,EventArgs.Empty);};Controls.Add(AutoConnect);
        Wired.Click+=(s,e)=>{if(Platform.HasValue)Choose(ConnectionMode.Usb);else ShowTransports(PhonePlatform.Android);};
        Wireless.Click+=(s,e)=>{if(Platform.HasValue)Choose(ConnectionMode.Wireless);else ShowTransports(PhonePlatform.Ios);};
        BackToPlatforms.Text=BackToPlatforms.AccessibleName="返回";
        BackToPlatforms.Font=hint;BackToPlatforms.FlatStyle=FlatStyle.Flat;BackToPlatforms.FlatAppearance.BorderSize=0;
        BackToPlatforms.Cursor=Cursors.Hand;BackToPlatforms.TabIndex=3;
        BackToPlatforms.Click+=(s,e)=>ShowPlatforms();Controls.Add(BackToPlatforms);
        cancel.Text="取消";cancel.AccessibleName="取消连接，返回选择";cancel.Font=subtitle;cancel.FlatStyle=FlatStyle.Flat;cancel.TextAlign=ContentAlignment.MiddleCenter;
        cancel.FlatAppearance.BorderSize=0;cancel.Cursor=Cursors.Hand;cancel.Visible=false;
        cancel.Click+=(s,e)=>{var handler=SelectionCancelled;if(handler!=null)handler(this,EventArgs.Empty);};Controls.Add(cancel);
        export.Text=export.AccessibleName="导出诊断";export.Font=hint;export.TextAlign=ContentAlignment.MiddleCenter;export.LinkColor=Theme.Accent;export.ActiveLinkColor=Theme.Accent;export.LinkBehavior=LinkBehavior.HoverUnderline;export.TabIndex=4;export.Visible=false;
        export.LinkClicked+=(s,e)=>{var handler=DiagnosticsRequested;if(handler!=null)handler(this,EventArgs.Empty);};Controls.Add(export);
        Resize+=(s,e)=>LayoutContent();
        animation.Tick+=(s,e)=>Advance(Math.Min(1,motion.ElapsedMilliseconds/180f));
        UpdateOptions();
    }
    void UpdateOptions() {
        if(!Platform.HasValue) {
            AccessibleName="选择设备系统";
            Wired.SetOption("Android","",null);
            Wireless.SetOption("iPhone / iPad","",null);
            return;
        }
        AccessibleName=Platform==PhonePlatform.Ios?"iPhone 连接方式":"Android 连接方式";
        Wired.SetOption("有线连接","","cable");
        Wireless.SetOption("无线连接","","wifi");
    }
    public void ShowPlatforms(){Platform=null;UpdateOptions();ResetChoice();AutoScrollPosition=Point.Empty;}
    public void ShowTransports(PhonePlatform platform){Platform=platform;UpdateOptions();ResetChoice();AutoScrollPosition=Point.Empty;}
    public void ShowPairing(string message="",bool showAddress=false,bool keepCode=false) {
        if(Platform!=PhonePlatform.Android)return;
        if(Pairing==null) {
            Pairing=new AndroidPairingPage {Visible=false};
            Pairing.Back.Click+=(s,e)=>ResetChoice();
            Pairing.Export.LinkClicked+=(s,e)=>{if(DiagnosticsRequested!=null)DiagnosticsRequested(this,EventArgs.Empty);};
            Controls.Add(Pairing);
            if(PairingCreated!=null)PairingCreated(Pairing);
        }
        animation.Stop();motion.Stop();progress=0;Connecting=false;SelectedMode=null;
        error="";AccessibleDescription=message;
        PairingActive=true;AutoScrollMinSize=Size.Empty;AutoScrollPosition=Point.Empty;
        Visible=true;BringToFront();LayoutContent();
        Pairing.Visible=true;Pairing.BringToFront();Pairing.Open(message,showAddress,keepCode);
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);LayoutContent();}
    protected override void OnScroll(ScrollEventArgs e){base.OnScroll(e);LayoutContent();Invalidate();}
    void LayoutContent() {
        if(arranging)return;arranging=true;
        try {
        if(PairingActive) {
            Wired.Visible=Wireless.Visible=AutoConnect.Visible=BackToPlatforms.Visible=cancel.Visible=export.Visible=false;
            Invalidate();return;
        }
        float dpi=1;using(var graphics=CreateGraphics())dpi=graphics.DpiX/96f;
        scale=Math.Min(dpi,Math.Max(0.75f,Width/320f));
        groupWidth=Math.Min(Px(304),Math.Max(1,Width-Px(48)));groupLeft=(Width-groupWidth)/2;
        rowHeight=Math.Max(Px(66),Wired.MinimumContentHeight);
        int errorHeight=MeasureError(groupWidth),linkHeight=Math.Max(hint.Height+8,Px(26));
        int header=HeaderHeight+BrandMarkSpace;
        int errorSpacing=error.Length>0?linkHeight+Px(12):0;
        int rowOffset=header+Px(24)+errorHeight+errorSpacing;
        int checkboxHeight=Math.Max(hint.Height+8,Px(28));
        int footerHeight=Platform.HasValue?Px(16)+checkboxHeight+Px(16):Px(12);
        int total=rowOffset+rowHeight*2+Px(12)+footerHeight;
        bool overflow=!Connecting&&total+Px(24)>Height;
        if(overflow){
            int contentWidth=Math.Max(1,Width-SystemInformation.VerticalScrollBarWidth);
            groupWidth=Math.Min(Px(304),Math.Max(1,contentWidth-Px(48)));groupLeft=(contentWidth-groupWidth)/2;
            int added=MeasureError(groupWidth)-errorHeight;
            errorHeight+=added;rowOffset+=added;total+=added;
        }
        var minimum=overflow?new Size(0,total+Px(24)):Size.Empty;if(AutoScrollMinSize!=minimum)AutoScrollMinSize=minimum;
        Point scroll=AutoScrollPosition;
        groupTop=Math.Max(Px(12),(Height-total)/2);
        float eased=progress*progress*(3-2*progress);int shift=(int)(Px(8)*eased);
        Wired.ScaleFactor=Wireless.ScaleFactor=scale;
        Wired.ContentOpacity=Wireless.ContentOpacity=1-eased;
        ErrorBounds=new Rectangle(groupLeft+scroll.X,groupTop+scroll.Y+header+Px(8),groupWidth,errorHeight);
        export.SetBounds(groupLeft+scroll.X,ErrorBounds.Bottom+Px(4),groupWidth,linkHeight);export.Visible=error.Length>0&&!Connecting;
        Wired.SetBounds(groupLeft+scroll.X,groupTop+scroll.Y+rowOffset-shift,groupWidth,rowHeight);
        Wireless.SetBounds(groupLeft+scroll.X,Wired.Bottom+Px(12),groupWidth,rowHeight);
        Wired.Visible=Wireless.Visible=progress<1;
        int backWidth=Px(58);
        AutoConnect.SetBounds(groupLeft+scroll.X+Px(4),Wireless.Bottom+Px(16),Math.Max(1,groupWidth-backWidth-Px(8)),checkboxHeight);
        BackToPlatforms.SetBounds(groupLeft+scroll.X+groupWidth-backWidth,AutoConnect.Top,backWidth,checkboxHeight);
        AutoConnect.Visible=BackToPlatforms.Visible=Platform.HasValue&&!Connecting;
        int stateHeight=Math.Max(subtitle.Height+10,Px(32)),cancelHeight=Math.Max(subtitle.Height+10,Px(36));
        int stateTop=(Height-stateHeight-Px(12)-cancelHeight)/2;
        ConnectingBounds=new Rectangle(groupLeft,stateTop,groupWidth,stateHeight);
        cancel.SetBounds(groupLeft,ConnectingBounds.Bottom+Px(12),groupWidth,cancelHeight);
        cancel.Visible=Connecting&&progress>=1;
        Invalidate();Wired.Invalidate();Wireless.Invalidate();
        } finally {arranging=false;}
    }
    int MeasureError(int width) {
        if(error.Length==0)return 0;
        using(var graphics=CreateGraphics())
            return TextRenderer.MeasureText(graphics,error,hint,new Size(width,int.MaxValue),TextFormatFlags.NoPadding|TextFormatFlags.WordBreak).Height+Px(6);
    }
    internal void Choose(ConnectionMode mode) {
        if(!Platform.HasValue||SelectedMode.HasValue||PairingActive)return;
        if(mode!=ConnectionMode.Usb && mode!=ConnectionMode.Wireless)throw new ArgumentOutOfRangeException("mode");
        SelectedMode=mode;Wired.Enabled=Wireless.Enabled=false;
        var handler=ConnectionChosen;if(handler!=null)handler(this,EventArgs.Empty);
    }
    public void BeginConnecting(ConnectionMode mode) {
        bool fromPairing=PairingActive;
        PairingActive=false;if(Pairing!=null)Pairing.Visible=false;
        Visible=true;BringToFront();
        SelectedMode=mode;Connecting=true;error="";AccessibleDescription="";Wired.Enabled=Wireless.Enabled=false;
        if(fromPairing){progress=1;LayoutContent();return;}
        progress=0;motion.Restart();animation.Start();LayoutContent();
    }
    internal void Advance(float value) {
        progress=Math.Max(0,Math.Min(1,value));if(progress>=1){animation.Stop();motion.Stop();}
        LayoutContent();
    }
    public void ResetChoice(string message="") {
        ClosePairing();
        Visible=true;BringToFront();
        animation.Stop();motion.Stop();progress=0;Connecting=false;SelectedMode=null;error=message??"";AccessibleDescription=error;
        Wired.Enabled=Wireless.Enabled=true;LayoutContent();
    }
    void ClosePairing(){
        PairingActive=false;
        if(Pairing!=null){Pairing.Visible=false;Pairing.Clear();}
    }
    public void Finish(){animation.Stop();motion.Stop();Connecting=false;ClosePairing();Visible=false;}
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);var graphics=e.Graphics;
        if(PairingActive)return;
        float eased=progress*progress*(3-2*progress),opacity=1-eased;
        var flags=TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
        int shift=(int)(Px(8)*eased)-AutoScrollPosition.Y;
        string title=Platform==PhonePlatform.Ios?"iPhone / iPad":Platform==PhonePlatform.Android?"Android":"飞地 Enclave";
        if(BrandMarkSpace>0&&opacity>0){
            int size=Px(34);
            var bounds=new Rectangle(groupLeft+(groupWidth-size)/2,groupTop-shift,size,size);
            if(!Theme.Dark)graphics.DrawImage(brandMark,bounds);
            else using(var ink=new System.Drawing.Imaging.ImageAttributes()){
                ink.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(new[]{
                    new[]{-1f,0f,0f,0f,0f},new[]{0f,-1f,0f,0f,0f},new[]{0f,0f,-1f,0f,0f},
                    new[]{0f,0f,0f,1f,0f},new[]{1f,1f,1f,0f,1f}
                }));
                graphics.DrawImage(brandMark,bounds,0,0,brandMark.Width,brandMark.Height,GraphicsUnit.Pixel,ink);
            }
        }
        TextRenderer.DrawText(graphics,title,brand,new Rectangle(groupLeft,groupTop-shift+BrandMarkSpace,groupWidth,HeaderHeight),Blend(Theme.Surface,Theme.Text,opacity),flags);
        if(error.Length>0)TextRenderer.DrawText(graphics,error,hint,ErrorBounds,Theme.Dark?Color.FromArgb(242,158,155):Color.FromArgb(172,48,48),TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak);
        if(Connecting)TextRenderer.DrawText(graphics,"正在连接",subtitle,ConnectingBounds,Blend(Theme.Surface,Theme.Text,eased),flags);
    }
    internal static Color Blend(Color a,Color b,float value) {
        value=Math.Max(0,Math.Min(1,value));return Color.FromArgb((int)(a.R+(b.R-a.R)*value),(int)(a.G+(b.G-a.G)*value),(int)(a.B+(b.B-a.B)*value));
    }
    protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);if(disposing){brand.Dispose();subtitle.Dispose();hint.Dispose();}}
}

sealed class ConnectionRow : Button {
    string detailText,iconName;
    readonly Font heading=AppFonts.Create(13F),detail=AppFonts.Create(9F);
    readonly Timer animation=new Timer {Interval=16};
    bool hovered,pressed;
    float feedback;
    public float ScaleFactor=1,ContentOpacity=1;
    public int MinimumContentHeight {get{return heading.Height+(string.IsNullOrEmpty(detailText)?0:detail.Height+6)+UiMetrics.Px(16);}}
    public ConnectionRow(ConnectionMode mode) {
        SetOption(mode==ConnectionMode.Usb?"有线连接":"无线连接",mode==ConnectionMode.Usb?"USB 数据线":"同一 Wi-Fi",mode==ConnectionMode.Usb?"cable":"wifi");
        Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Theme.Surface;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        animation.Tick+=(s,e)=>{float target=pressed?1:hovered||Focused?0.35f:0;feedback+=(target-feedback)*0.25f;if(Math.Abs(target-feedback)<0.01f){feedback=target;animation.Stop();}Invalidate();};
    }
    public void SetOption(string title,string description,string icon) {
        Text=AccessibleName=title;AccessibleDescription=detailText=description;iconName=icon;Invalidate();
    }
    void Feedback(){animation.Start();Invalidate();}
    public override void NotifyDefault(bool value){base.NotifyDefault(false);}
    protected override bool ShowFocusCues {get{return false;}}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Feedback();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=pressed=false;Feedback();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Feedback();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Feedback();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Feedback();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);pressed=false;Feedback();}
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Space){pressed=true;Feedback();}}
    protected override void OnKeyUp(KeyEventArgs e){base.OnKeyUp(e);pressed=false;Feedback();}
    protected override void OnPaint(PaintEventArgs e) {
        var graphics=e.Graphics;graphics.Clear(Theme.Surface);graphics.SmoothingMode=SmoothingMode.AntiAlias;
        float s=ScaleFactor,alpha=ContentOpacity,inset=1+feedback*1.2f*s;
        Color surface=Theme.Card;
        surface=ConnectionHome.Blend(surface,Theme.Hover,feedback*0.45f);
        using(var path=Rounded(new RectangleF(inset,inset,Width-inset*2,Height-inset*2),12*s))
        using(var fill=new SolidBrush(ConnectionHome.Blend(Theme.Surface,surface,alpha)))
        using(var border=new Pen(ConnectionHome.Blend(Theme.Surface,ConnectionHome.Blend(Theme.Border,Theme.Accent,feedback),alpha),s)) {
            graphics.FillPath(fill,path);graphics.DrawPath(border,path);
        }
        if(iconName!=null)StandardIcons.Draw(graphics,iconName,new RectangleF(22*s,(Height-24*s)/2,24*s,24*s),Theme.Text,alpha);
        StandardIcons.Draw(graphics,"arrow-right",new RectangleF(Width-36*s+feedback*2*s,(Height-16*s)/2,16*s,16*s),Theme.Muted,alpha*0.7f);
        bool details=!string.IsNullOrEmpty(detailText)&&Width>=280;int left=(int)((iconName==null?22:62)*s),available=Math.Max(1,Width-left-(int)(48*s));
        int headingTop=details?(Height-heading.Height-detail.Height-6)/2:(Height-heading.Height)/2;
        var flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(graphics,Text,heading,new Rectangle(left,headingTop,available,heading.Height+3),ConnectionHome.Blend(Theme.Surface,Theme.Text,alpha),flags);
        if(details)TextRenderer.DrawText(graphics,detailText,detail,new Rectangle(left,headingTop+heading.Height+6,available,detail.Height+3),ConnectionHome.Blend(Theme.Surface,Theme.Muted,alpha),flags);
    }
    internal static GraphicsPath Rounded(RectangleF r,float radius) {
        float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));var path=new GraphicsPath();
        path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
    }
    protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);if(disposing){heading.Dispose();detail.Dispose();}}
}
