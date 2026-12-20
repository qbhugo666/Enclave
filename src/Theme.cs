using System.Drawing;
using System;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Theme {
    public const string Version = "0.16.1";
    public static bool Dark;
    public static Color Surface {get{return Dark?Color.FromArgb(17,17,17):Color.FromArgb(247,247,245);}}
    public static Color Card {get{return Dark?Color.FromArgb(28,28,27):Color.White;}}
    public static Color Outline {get{return Dark?Color.Black:Color.White;}}
    public static Color Text {get{return Dark?Color.FromArgb(247,247,245):Color.FromArgb(17,17,17);}}
    public static Color Muted {get{return Dark?Color.FromArgb(189,189,183):Color.FromArgb(89,89,86);}}
    public static Color Accent {get{return Dark?Color.FromArgb(181,198,191):Color.FromArgb(79,98,93);}}
    public static Color Hover {get{return Dark?Color.FromArgb(38,38,36):Color.FromArgb(240,240,238);}}
    public static void Apply(Control control) {
        control.BackColor=Surface;control.ForeColor=Text;
        var button=control as Button;if(button!=null){button.FlatAppearance.MouseOverBackColor=Hover;button.FlatAppearance.MouseDownBackColor=Hover;}
        var link=control as LinkLabel;if(link!=null){link.LinkColor=Accent;link.ActiveLinkColor=Accent;}
        foreach(Control child in control.Controls)Apply(child);
        control.Invalidate();
    }
    static readonly Font bodyFont=AppFonts.Create(11F),titleFont=AppFonts.Create(10.5F),menuFont=AppFonts.Create(10.5F);
    public static Font Body {get {return bodyFont;}}
    public static Font Title {get {return titleFont;}}
    public static Color Border {get{return Dark?Color.FromArgb(65,65,63):Color.FromArgb(220,220,216);}}
    public static void StyleMenu(ToolStripDropDown menu) {
        menu.Font=menuFont;menu.BackColor=Surface;menu.ForeColor=Text;
        menu.Renderer=new ModernMenuRenderer();menu.Padding=new Padding(UiMetrics.Px(8));
        var dropdown=menu as ToolStripDropDownMenu;if(dropdown!=null){dropdown.ShowImageMargin=false;dropdown.ShowCheckMargin=false;}
        menu.SizeChanged+=(s,e)=>RoundMenu(menu);menu.Opening+=(s,e)=>RoundMenu(menu);
        menu.ShowItemToolTips=true;
        int width=UiMetrics.Px(228);
        using(var graphics=menu.CreateGraphics())foreach(ToolStripItem item in menu.Items)if(!(item is ToolStripSeparator))width=Math.Max(width,TextRenderer.MeasureText(graphics,item.Text,menuFont).Width+UiMetrics.Px(84));
        int height=menu.Padding.Vertical;
        foreach(ToolStripItem item in menu.Items) {
            item.ForeColor=Text;
            if(item is ToolStripSeparator){item.AutoSize=false;item.Size=new Size(width,UiMetrics.Px(1));item.Margin=new Padding(UiMetrics.Px(8),UiMetrics.Px(5),UiMetrics.Px(8),UiMetrics.Px(5));height+=item.Height+item.Margin.Vertical;continue;}
            item.AutoSize=false;item.Size=new Size(width,Math.Max(UiMetrics.Px(40),menu.Font.Height+UiMetrics.Px(14)));item.Padding=new Padding(0);
            height+=item.Height+item.Margin.Vertical;
            var sub=item as ToolStripMenuItem;
            if(sub!=null && sub.DropDownItems.Count>0)StyleMenu(sub.DropDown);
        }
        menu.AutoSize=false;menu.Size=new Size(width+menu.Padding.Horizontal,height);menu.PerformLayout();
    }
    static void RoundMenu(ToolStripDropDown menu){var old=menu.Region;var shape=new PhoneCorners{Width=menu.Width,Height=menu.Height};for(int i=0;i<4;i++)shape.Radii[i]=UiMetrics.Px(12);menu.Region=PhoneCorners.RegionFor(menu.Size,shape);if(old!=null)old.Dispose();}
    public static ToolStripMenuItem Item(string text,string icon,EventHandler action=null){var item=new ToolStripMenuItem(text){Tag=icon};if(action!=null)item.Click+=action;return item;}
}
class ModernMenuRenderer : ToolStripProfessionalRenderer {
    public ModernMenuRenderer():base(new ModernColors()){RoundedEdges=true;}
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){
        var rect=new Rectangle(Point.Empty,e.ToolStrip.Size);
        using(var brush=new LinearGradientBrush(rect,Theme.Dark?Color.FromArgb(39,45,55):Color.White,Theme.Dark?Color.FromArgb(17,17,17):Color.FromArgb(245,247,250),90F))e.Graphics.FillRectangle(brush,e.AffectedBounds);
    }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        if(e.Item.Selected&&e.Item.Enabled)using(var path=Rounded(new Rectangle(UiMetrics.Px(2),UiMetrics.Px(2),e.Item.Width-UiMetrics.Px(4),e.Item.Height-UiMetrics.Px(4)),UiMetrics.Px(8)))using(var brush=new SolidBrush(Theme.Hover))e.Graphics.FillPath(brush,path);
        string icon=e.Item.Tag as string;
        if(!string.IsNullOrEmpty(icon))StandardIcons.Draw(e.Graphics,icon,new RectangleF(UiMetrics.Px(14),(e.Item.Height-UiMetrics.Px(18))/2f,UiMetrics.Px(18),UiMetrics.Px(18)),e.Item.Enabled?Theme.Text:Theme.Muted);
        var item=e.Item as ToolStripMenuItem;
        if(item!=null&&item.Checked){float x=e.Item.Width-UiMetrics.Px(24),y=e.Item.Height/2f;using(var pen=new Pen(Theme.Accent,UiMetrics.Px(1.5f))){pen.StartCap=pen.EndCap=LineCap.Round;e.Graphics.DrawLines(pen,new[]{new PointF(x-UiMetrics.Px(4),y),new PointF(x-UiMetrics.Px(1),y+UiMetrics.Px(3)),new PointF(x+UiMetrics.Px(5),y-UiMetrics.Px(4))});}}
        if(item!=null&&item.HasDropDownItems){float x=item.Width-UiMetrics.Px(22),y=item.Height/2f,s=UiMetrics.Scale;using(var pen=new Pen(Theme.Muted,1.6f*s)){pen.StartCap=pen.EndCap=LineCap.Round;e.Graphics.DrawLines(pen,new[]{new PointF(x-2*s,y-3*s),new PointF(x+1*s,y),new PointF(x-2*s,y+3*s)});}}
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var path=Rounded(new Rectangle(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1),UiMetrics.Px(12)))using(var pen=new Pen(Theme.Border))e.Graphics.DrawPath(pen,path);
        using(var path=Rounded(new Rectangle(1,1,e.ToolStrip.Width-3,e.ToolStrip.Height-3),UiMetrics.Px(11)))using(var pen=new Pen(Color.FromArgb(Theme.Dark?18:140,Color.White)))e.Graphics.DrawPath(pen,path);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){using(var pen=new Pen(Color.FromArgb(100,Theme.Border)))e.Graphics.DrawLine(pen,UiMetrics.Px(8),e.Item.Height/2,e.Item.Width-UiMetrics.Px(8),e.Item.Height/2);}
    static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle r,int radius){
        var path=new System.Drawing.Drawing2D.GraphicsPath();int d=radius*2;
        path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
        int left=UiMetrics.Px(e.Item.Tag is string?46:16);
        TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,new Rectangle(left,0,Math.Max(1,e.Item.Width-left-UiMetrics.Px(36)),e.Item.Height),e.Item.Enabled?Theme.Text:Theme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {}
}
class ModernColors : ProfessionalColorTable {
    public override Color ToolStripDropDownBackground {get{return Theme.Surface;}}
    public override Color ImageMarginGradientBegin {get{return Theme.Surface;}}
    public override Color ImageMarginGradientMiddle {get{return Theme.Surface;}}
    public override Color ImageMarginGradientEnd {get{return Theme.Surface;}}
    public override Color MenuItemSelected {get{return Theme.Hover;}}
    public override Color MenuItemBorder {get{return Theme.Hover;}}
    public override Color MenuBorder {get{return Theme.Border;}}
    public override Color MenuItemSelectedGradientBegin {get{return Theme.Hover;}}
    public override Color MenuItemSelectedGradientEnd {get{return Theme.Hover;}}
    public override Color SeparatorDark {get{return Theme.Border;}}
    public override Color SeparatorLight {get{return Theme.Surface;}}
    public override Color CheckBackground {get{return Theme.Surface;}}
    public override Color CheckSelectedBackground {get{return Theme.Hover;}}
}
class ChromeButton : Button {
    public string Symbol;
    public bool Toggled;
    bool hovered,pressed;
    public ChromeButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=pressed=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){pressed=false;Invalidate();}}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);pressed=false;Invalidate();}
    protected override bool ShowFocusCues {get{return false;}}
    public override void NotifyDefault(bool value){base.NotifyDefault(false);}
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        float scale=UiMetrics.Scale;e.Graphics.ScaleTransform(scale,scale);
        float x=ClientSize.Width/(2*scale),y=ClientSize.Height/(2*scale);
        if(hovered||pressed){using(var path=new GraphicsPath()){var box=new RectangleF(x-17,y-17,34,34);path.AddArc(box.Left,box.Top,14,14,180,90);path.AddArc(box.Right-14,box.Top,14,14,270,90);path.AddArc(box.Right-14,box.Bottom-14,14,14,0,90);path.AddArc(box.Left,box.Bottom-14,14,14,90,90);path.CloseFigure();using(var fill=new SolidBrush(Symbol=="close"?Color.FromArgb(pressed?190:215,65,76):Theme.Hover))e.Graphics.FillPath(fill,path);}}
        Color ink=Symbol=="close"&&hovered?Color.White:Symbol=="pin"&&Toggled?Theme.Accent:ForeColor;
        using(var pen=new Pen(ink,2.2f))using(var brush=new SolidBrush(ink)) {
            pen.StartCap=pen.EndCap=LineCap.Round;
            if(Symbol=="close"){e.Graphics.DrawLine(pen,x-6.5f,y-6.5f,x+6.5f,y+6.5f);e.Graphics.DrawLine(pen,x+6.5f,y-6.5f,x-6.5f,y+6.5f);}
            else if(Symbol=="minimize")e.Graphics.DrawLine(pen,x-7,y,x+7,y);
            else if(Symbol=="more")for(int i=-1;i<=1;i++)e.Graphics.FillEllipse(brush,x+i*6-1.5f,y-1.5f,3,3);
            else {
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(x,y);e.Graphics.RotateTransform(35);
                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                e.Graphics.DrawLine(pen,-4,-6,4,-6);
                e.Graphics.DrawLines(pen,new[]{new PointF(-2.5f,-6),new PointF(-2.5f,-2),new PointF(-5,2),new PointF(5,2),new PointF(2.5f,-2),new PointF(2.5f,-6)});
                e.Graphics.DrawLine(pen,0,2,0,7);e.Graphics.Restore(state);
            }
        }
    }
}
