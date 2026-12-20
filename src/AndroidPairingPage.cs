using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class AndroidPairingPage : UserControl {
    readonly Font heading=AppFonts.Create(18F),small=AppFonts.Create(9F),digits=AppFonts.Create(16F);
    readonly Label title=new Label {Text="无线连接",TextAlign=ContentAlignment.MiddleCenter};
    readonly Label directions=new Label {Text="手机「开发者选项」→「无线调试」\n选择「使用配对码配对设备」",TextAlign=ContentAlignment.MiddleCenter};
    readonly Label codeLabel=new Label {Text="六位配对码"};
    readonly Label addressLabel=new Label {Text="配对地址和端口"};
    readonly Label status=new Label {TextAlign=ContentAlignment.MiddleLeft};
    internal readonly LinkLabel Export=new LinkLabel {Text="导出诊断",TextAlign=ContentAlignment.MiddleLeft,LinkBehavior=LinkBehavior.HoverUnderline};
    internal readonly LinkLabel Guide=new LinkLabel {Text="使用教程",TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline};
    readonly PairingField code=new PairingField("六位配对码",6);
    readonly PairingField address=new PairingField("配对地址和端口",21);
    internal readonly Button Submit=new PairingAction(true) {Text="连接"};
    internal readonly Button Back=new Button {Text="返回"};
    internal readonly Button Cable=new PairingAction(false) {Text="用数据线设置"};
    internal TextBox CodeInput {get{return code.Input;}}
    internal TextBox AddressInput {get{return address.Input;}}
    internal string Endpoint {get{return address.Visible?address.Input.Text.Trim():"";}}
    internal string PairingCode {get{return code.Input.Text.Trim();}}
    public event EventHandler PairRequested;
    bool manualAddress,showDiagnostics,arranging;
    float scale=1;

    public AndroidPairingPage() {
        Dock=DockStyle.Fill;AutoScroll=true;AccessibleName="Android 无线设置";TabStop=false;
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        title.Font=heading;directions.Font=codeLabel.Font=addressLabel.Font=status.Font=Export.Font=Guide.Font=small;
        code.Input.Font=digits;code.Input.UseSystemPasswordChar=true;code.Input.ImeMode=ImeMode.Disable;
        address.Input.Font=Theme.Body;address.Input.ImeMode=ImeMode.Disable;
        code.TabIndex=0;address.TabIndex=1;Submit.TabIndex=2;Cable.TabIndex=3;Back.TabIndex=4;Guide.TabIndex=5;Export.TabIndex=6;
        foreach(var button in new[]{Submit,Back,Cable}) {
            button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;
            button.Margin=Padding.Empty;button.Cursor=Cursors.Hand;
        }
        Submit.Font=Cable.Font=Theme.Body;
        Back.Font=small;
        Submit.Click+=(s,e)=>{
            if(!WirelessConnection.ValidPairingCode(PairingCode)) {
                ShowValidation("请输入六位配对码。",code.Input);
                return;
            }
            if(manualAddress&&!WirelessConnection.ValidPairingAddress(Endpoint)) {
                ShowValidation("请输入手机显示的地址和端口。",address.Input);
                return;
            }
            if(PairRequested!=null)PairRequested(this,EventArgs.Empty);
        };
        foreach(var input in new[]{code.Input,address.Input})input.KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Submit.PerformClick();}
            if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Back.PerformClick();}
        };
        Controls.AddRange(new Control[]{title,directions,codeLabel,code,addressLabel,address,status,Submit,Back,Cable,Export,Guide});
        ApplyPalette();
    }

    public void Open(string message,bool showAddress,bool keepCode) {
        if(!keepCode)code.Input.Clear();
        manualAddress|=showAddress;
        status.Text=message;showDiagnostics=message.Length>0;
        ApplyPalette();
        AutoScrollPosition=Point.Empty;
        Arrange();
        if(showAddress&&keepCode)address.Input.Focus();else code.Input.Focus();
    }

    public void Clear() {
        manualAddress=showDiagnostics=false;address.Input.Clear();code.Input.Clear();status.Text="";
    }

    public void ApplyPalette() {
        BackColor=Theme.Surface;
        title.ForeColor=Theme.Text;directions.ForeColor=codeLabel.ForeColor=addressLabel.ForeColor=Theme.Muted;
        status.ForeColor=Theme.Dark?Color.FromArgb(242,158,155):Color.FromArgb(172,48,48);
        Export.LinkColor=Export.ActiveLinkColor=Guide.LinkColor=Guide.ActiveLinkColor=Theme.Accent;
        code.ApplyPalette();address.ApplyPalette();
        Submit.Invalidate();Cable.Invalidate();
        Back.BackColor=Theme.Surface;Back.ForeColor=Theme.Muted;
        Back.FlatAppearance.MouseOverBackColor=Back.FlatAppearance.MouseDownBackColor=Theme.Hover;
    }

    void ShowValidation(string message,Control field) {
        status.Text=message;Arrange();field.Focus();
    }
    int Px(float value){return (int)Math.Round(value*scale);}
    protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);Arrange();}
    protected override void OnScroll(ScrollEventArgs e){base.OnScroll(e);Arrange();}
    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);
        if(disposing){heading.Dispose();small.Dispose();digits.Dispose();}
    }

    void Arrange() {
        if(arranging||!Visible||Width<1)return;
        arranging=true;
        try {
            using(var canvas=CreateGraphics())scale=Math.Min(canvas.DpiX/96f,Math.Max(0.65f,Width/320f));
            int width=Math.Min(Px(304),Math.Max(1,Width-Px(48)));
            int total=ArrangeColumn(width,0,0,false);
            bool scroll=total+Px(24)>Height;
            int available=Width-(scroll?SystemInformation.VerticalScrollBarWidth:0);
            if(scroll) {
                width=Math.Min(width,Math.Max(1,available-Px(48)));
                total=ArrangeColumn(width,0,0,false);
            }
            Size extent=scroll?new Size(0,total+Px(24)):Size.Empty;
            if(AutoScrollMinSize!=extent)AutoScrollMinSize=extent;
            ArrangeColumn(width,(available-width)/2,Math.Max(Px(12),(Height-total)/2)+AutoScrollPosition.Y,true);
        } finally {arranging=false;}
    }

    int ArrangeColumn(int width,int x,int top,bool place) {
        int y=top;
        Action<Control,int,int> row=(control,height,gap)=>{
            if(place)control.SetBounds(x,y,width,height);
            y+=height+gap;
        };
        row(title,heading.Height+Px(6),Px(12));
        row(directions,Measure(directions,width),Px(26));
        row(codeLabel,small.Height+Px(3),Px(6));
        row(code,Math.Max(Px(50),code.Input.PreferredHeight+Px(16)),0);
        if(place)address.Visible=addressLabel.Visible=manualAddress;
        if(manualAddress) {
            y+=Px(12);
            row(addressLabel,small.Height+Px(3),Px(6));
            row(address,Math.Max(Px(42),address.Input.PreferredHeight+Px(14)),0);
        }
        if(place){status.Visible=status.Text.Length>0;Export.Visible=showDiagnostics;}
        if(status.Text.Length>0){y+=Px(8);row(status,Measure(status,width),0);}
        if(showDiagnostics)row(Export,Math.Max(Px(28),small.Height+Px(8)),0);
        y+=Px(16);
        int actionHeight=Math.Max(Px(44),Submit.Font.Height+Px(14));
        row(Submit,actionHeight,Px(8));
        row(Cable,actionHeight,Px(8));
        int footer=Math.Max(Px(34),small.Height+Px(10));
        if(place) {
            Back.SetBounds(x,y,width/2,footer);
            Guide.SetBounds(x+width/2,y,width-width/2,footer);
        }
        return y-top+footer;
    }

    int Measure(Label label,int width) {
        return TextRenderer.MeasureText(label.Text,label.Font,new Size(width,int.MaxValue),TextFormatFlags.WordBreak).Height+Px(4);
    }

    sealed class PairingAction : Button {
        readonly bool primary;
        public PairingAction(bool primary) {
            this.primary=primary;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Theme.Surface);
            if(Width<3||Height<3)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color fill=primary?Theme.Text:Theme.Card;
            if(ClientRectangle.Contains(PointToClient(MousePosition)))
                fill=ConnectionHome.Blend(fill,Theme.Muted,Capture?0.24f:0.12f);
            bool focus=Focused&&ShowFocusCues;
            using(var shape=ConnectionRow.Rounded(new RectangleF(1,1,Width-2,Height-2),UiMetrics.Px(12)))
            using(var brush=new SolidBrush(fill))
            using(var border=new Pen(focus?Theme.Accent:primary?fill:Theme.Border,focus?2:1)) {
                e.Graphics.FillPath(brush,shape);e.Graphics.DrawPath(border,shape);
            }
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,primary?Theme.Surface:Theme.Text,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        }
    }

    sealed class PairingField : Panel {
        public readonly TextBox Input=new TextBox {BorderStyle=BorderStyle.None,TextAlign=HorizontalAlignment.Center,TabIndex=0};
        public PairingField(string name,int maxLength) {
            Input.AccessibleName=name;Input.MaxLength=maxLength;Controls.Add(Input);
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
            Input.GotFocus+=(s,e)=>Invalidate();Input.LostFocus+=(s,e)=>Invalidate();
        }
        public void ApplyPalette(){BackColor=Theme.Surface;Input.BackColor=Theme.Card;Input.ForeColor=Theme.Text;Invalidate();}
        protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);Input.SetBounds(12,(Height-Input.PreferredHeight)/2,Math.Max(1,Width-24),Input.PreferredHeight);}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Input.Focus();}
        protected override void OnPaint(PaintEventArgs e) {
            if(Width<3||Height<3)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var shape=ConnectionRow.Rounded(new RectangleF(1,1,Width-2,Height-2),UiMetrics.Px(12)))
            using(var fill=new SolidBrush(Theme.Card))
            using(var stroke=new Pen(Input.Focused?Theme.Accent:Theme.Border,Input.Focused?2:1)){
                e.Graphics.FillPath(fill,shape);e.Graphics.DrawPath(stroke,shape);
            }
        }
    }
}
