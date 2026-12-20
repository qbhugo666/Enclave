using System;
using System.Drawing;
using System.Windows.Forms;

// Buffer only the title and its controls. The native video must keep its own renderer.
sealed class ChromePanel : Panel {
    public ChromePanel(){DoubleBuffered=true;ResizeRedraw=true;}
    protected override CreateParams CreateParams {
        get{var parameters=base.CreateParams;parameters.ExStyle|=0x02000000;return parameters;}
    }
}

// A child of the host, so the visible rim moves in the same surface as the phone.
// Only the outermost physical pixel is painted; the wider resize target stays separate.
sealed class ChromeOutline : Control {
    Region phoneJoins;
    public ChromeOutline(){
        TabStop=false;AccessibleRole=AccessibleRole.None;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
    }
    public void SetOutline(Size size,Region outer) {
        var border=outer.Clone();
        using(var inner=outer.Clone()) {
            foreach(var offset in new[]{new Point(-1,0),new Point(1,0),new Point(0,-1),new Point(0,1)})
                using(var shifted=outer.Clone()){shifted.Translate(offset.X,offset.Y);inner.Intersect(shifted);}
            border.Exclude(inner);
        }
        // The collapsed rim already covers these edge pixels. Keep that coverage
        // when the outer rim moves onto the revealed controls, so no extra video
        // row becomes visible at either phone/control seam.
        if(phoneJoins!=null)border.Union(phoneJoins);
        border.Intersect(outer);
        Bounds=new Rectangle(Point.Empty,size);
        var old=Region;Region=border;if(old!=null)old.Dispose();
    }
    public void SetPhoneJoins(Rectangle phone,Region shape) {
        var joins=shape.Clone();
        using(var rows=new Region(new Rectangle(0,0,phone.Width,1))) {
            rows.Union(new Rectangle(0,Math.Max(0,phone.Height-1),phone.Width,1));joins.Intersect(rows);
        }
        joins.Translate(phone.Left,phone.Top);
        var old=phoneJoins;phoneJoins=joins;if(old!=null)old.Dispose();
    }
    protected override void OnPaint(PaintEventArgs e){using(var brush=new SolidBrush(BackColor))e.Graphics.FillRectangle(brush,e.ClipRectangle);}
    protected override void WndProc(ref Message message) {
        if(message.Msg==0x84){message.Result=new IntPtr(-1);return;}
        base.WndProc(ref message);
    }
    protected override void Dispose(bool disposing){if(disposing && phoneJoins!=null){phoneJoins.Dispose();phoneJoins=null;}base.Dispose(disposing);}
}
