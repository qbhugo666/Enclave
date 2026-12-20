using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

static class TypographyTests {
    public static void Run() {
        using(var overlay=new SleepOverlay()) {
            overlay.Size=new Size(330,700);overlay.CreateControl();
            var heading=(Label)typeof(SleepOverlay).GetField("heading",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(overlay);
            foreach(bool waking in new[]{false,true,false}) {
                overlay.SetWaking(waking);
                if(heading.Text!="已锁屏" || overlay.AccessibleName!="已锁屏")throw new Exception("Sleep heading changed during a wake transition");
                Size preferred=heading.GetPreferredSize(Size.Empty);
                if(heading.Font.Name.IndexOf("MiSans",StringComparison.OrdinalIgnoreCase)<0)throw new Exception("MiSans was not loaded: "+heading.Font.Name);
                if(heading.Height<preferred.Height || heading.Height<heading.Font.Height+12 || heading.Width<preferred.Width)
                    throw new Exception("Sleep heading clips its measured font");
                using(var bitmap=new Bitmap(heading.Width,heading.Height)) {
                    heading.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                    // The previous 30 px box cut glyphs at its edges on this 150% DPI host.
                    // A visible glyph must now have empty breathing room on both boundaries.
                    int ink=0,edgeInk=0;
                    for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++) {
                        Color c=bitmap.GetPixel(x,y);
                        if(Math.Abs(c.R-heading.BackColor.R)>30 || Math.Abs(c.G-heading.BackColor.G)>30 || Math.Abs(c.B-heading.BackColor.B)>30){ink++;if(y<2 || y>=bitmap.Height-2)edgeInk++;}
                    }
                    if(ink==0 || edgeInk!=0)throw new Exception("Heading glyph touches or exceeds vertical bounds");
                }
                Console.WriteLine("PASS: "+heading.Text+" font="+heading.Font.Name+", fontHeight="+heading.Font.Height+", boxHeight="+heading.Height+", preferredHeight="+preferred.Height+".");
            }
        }
    }
}
