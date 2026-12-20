using System;
using System.Drawing;
using System.Windows.Forms;

sealed class SleepOverlay : Panel {
    readonly Label heading=new Label();
    public event EventHandler WakeRequested;
    bool waking;
    readonly Panel content=new Panel();
    readonly LockSymbol symbol=new LockSymbol();
    public SleepOverlay() {
        Dock=DockStyle.Fill;BackColor=Theme.Surface;Visible=false;Cursor=Cursors.Hand;
        AccessibleName="已锁屏";AccessibleDescription="点亮手机屏幕";AccessibleRole=AccessibleRole.PushButton;
        SetStyle(ControlStyles.Selectable,true);TabStop=true;
        content.BackColor=BackColor;content.AccessibleName="熄屏状态";
        symbol.AccessibleName="锁屏图标";
        symbol.SetBounds(82,0,56,56);
        heading.Text="已锁屏";heading.TextAlign=ContentAlignment.MiddleCenter;heading.UseCompatibleTextRendering=true;heading.UseMnemonic=false;
        heading.Font=AppFonts.Create(14F);heading.ForeColor=Theme.Text;heading.Padding=new Padding(8,6,8,6);
        content.Controls.Add(symbol);content.Controls.Add(heading);
        Controls.Add(content);Resize+=(s,e)=>CenterContent();
        heading.TextChanged+=(s,e)=>LayoutContent();heading.FontChanged+=(s,e)=>LayoutContent();LayoutContent();
        // Child controls do not bubble mouse events: every part of the surface wakes.
        foreach(Control surface in new Control[]{this,content,symbol,heading})
            surface.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left || e.Button==MouseButtons.Right)RequestWake();};
    }
    void RequestWake(){if(!waking && WakeRequested!=null)WakeRequested(this,EventArgs.Empty);}
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Space){RequestWake();e.Handled=true;e.SuppressKeyPress=true;}
        base.OnKeyDown(e);
    }
    void CenterContent(){content.Location=new Point((ClientSize.Width-content.Width)/2,(ClientSize.Height-content.Height)/2);}
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);LayoutContent();}
    void LayoutContent(){
        // A fixed 30 px line clipped 14 pt text at 150% DPI. Measure the actual font.
        Size textSize=heading.GetPreferredSize(Size.Empty);
        int width=Math.Max(220,textSize.Width+16),height=Math.Max(heading.Font.Height+12,textSize.Height);
        content.Size=new Size(width,70+height);
        symbol.Location=new Point((width-symbol.Width)/2,0);
        heading.SetBounds(0,70,width,height);CenterContent();
    }
    public void SetWaking(bool waking) {
        this.waking=waking;Cursor=waking?Cursors.WaitCursor:Cursors.Hand;
    }
    sealed class LockSymbol : Control {
        public LockSymbol(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var pen=new Pen(Theme.Muted,2)) {
                e.Graphics.DrawArc(pen,17,7,22,28,180,180);e.Graphics.DrawRectangle(pen,11,22,34,27);e.Graphics.DrawLine(pen,28,32,28,39);
            }
        }
    }
}
