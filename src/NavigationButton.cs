using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Keep Button's click/keyboard/accessibility behavior, but paint no persistent focus border.
class NavigationButton : Button {
    public int Symbol;
    readonly Timer animation=new Timer {Interval=16};
    bool hovered,pressed;
    float feedback;
    bool disposed;
    public NavigationButton(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        animation.Tick+=(s,e)=>{
            float target=pressed?1:hovered?0.18f:0;
            feedback+=(target-feedback)*0.35f;
            if(Math.Abs(target-feedback)<0.01f){feedback=target;animation.Stop();}Invalidate();
        };
    }
    void RefreshFeedback(){if(disposed)return;animation.Start();Invalidate();}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;RefreshFeedback();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;pressed=false;RefreshFeedback();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=Enabled;RefreshFeedback();}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;RefreshFeedback();base.OnMouseUp(e);}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){pressed=false;RefreshFeedback();}}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);pressed=false;RefreshFeedback();}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){pressed=true;RefreshFeedback();}base.OnKeyDown(e);}
    protected override void OnKeyUp(KeyEventArgs e){pressed=false;RefreshFeedback();base.OnKeyUp(e);}
    protected override bool ShowFocusCues {get{return false;}}
    public override void NotifyDefault(bool value){base.NotifyDefault(false);}
    protected override void OnPaint(PaintEventArgs e){
        FlatAppearance.MouseOverBackColor=BackColor;FlatAppearance.MouseDownBackColor=BackColor;
        base.OnPaint(e);
        using(var background=new SolidBrush(BackColor))e.Graphics.FillRectangle(background,ClientRectangle);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        float scale=UiMetrics.Scale;g.ScaleTransform(scale,scale);
        float cx=ClientSize.Width/(2*scale),cy=ClientSize.Height/(2*scale);
        if(Enabled && feedback>0)using(var path=new GraphicsPath()) {
            var box=new RectangleF(cx-28,cy-18,56,36);float d=18;
            path.AddArc(box.Left,box.Top,d,d,180,90);path.AddArc(box.Right-d,box.Top,d,d,270,90);
            path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);path.AddArc(box.Left,box.Bottom-d,d,d,90,90);path.CloseFigure();
            using(var fill=new SolidBrush(Color.FromArgb((int)(feedback*34),Theme.Text)))g.FillPath(fill,path);
        }
        float size=21*(1-feedback*0.06f),x=cx-size/2,y=cy-size/2;
        using(var pen=new Pen(Enabled?ForeColor:Theme.Muted,2.4f)) {
            pen.LineJoin=LineJoin.Round;
            if(Symbol==0)g.DrawPolygon(pen,new[]{new PointF(x+size*.88f,y),new PointF(x+size*.06f,y+size/2),new PointF(x+size*.88f,y+size)});
            else if(Symbol==1)g.DrawEllipse(pen,x,y,size,size);
            else using(var square=new GraphicsPath()) {float d=6;square.AddArc(x,y,d,d,180,90);square.AddArc(x+size-d,y,d,d,270,90);square.AddArc(x+size-d,y+size-d,d,d,0,90);square.AddArc(x,y+size-d,d,d,90,90);square.CloseFigure();g.DrawPath(pen,square);}
        }
    }
    protected override void OnClick(EventArgs e){pressed=false;RefreshFeedback();base.OnClick(e);}
    protected override void Dispose(bool disposing){if(disposing){disposed=true;animation.Dispose();}base.Dispose(disposing);}
}
