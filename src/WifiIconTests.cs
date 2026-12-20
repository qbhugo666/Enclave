using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

static class WifiIconTests {
    public static void Run(ToolStripMenuItem connection) {
        bool originalTheme=Theme.Dark;
        try {
            foreach(bool dark in new[]{false,true}) {
                Theme.Dark=dark;
                using(var row=new ConnectionRow(ConnectionMode.Wireless)) {
                    foreach(float scale in new[]{0.75f,1f,1.25f,1.5f,2f}) {
                        row.Size=new Size(360,(int)(76*scale));
                        row.ScaleFactor=scale;
                        Rectangle icon=Rectangle.Round(new RectangleF(22*scale,(row.Height-24*scale)/2,24*scale,24*scale));
                        foreach(float opacity in new[]{1f,0.5f,0f}) {
                            row.ContentOpacity=opacity;
                            using(var image=new Bitmap(row.Width,row.Height)) {
                                row.DrawToBitmap(image,row.ClientRectangle);
                                CheckInk(image,icon,opacity);
                            }
                        }
                    }
                }
                CheckMenuItem(connection);
                CheckMenuItem(connection.DropDownItems[1]);
            }
        } finally {Theme.Dark=originalTheme;}
        Console.WriteLine("PASS: wireless row and both menu icons have two evenly spaced arcs and a visible dot in both themes; the row also fades cleanly.");
    }

    static void CheckMenuItem(ToolStripItem item) {
        int size=UiMetrics.Px(18);
        var icon=Rectangle.Round(new RectangleF(UiMetrics.Px(14),(item.Height-size)/2f,size,size));
        using(var image=new Bitmap(item.Width,item.Height))
        using(var graphics=Graphics.FromImage(image)) {
            graphics.Clear(Theme.Surface);
            item.Owner.Renderer.DrawMenuItemBackground(new ToolStripItemRenderEventArgs(graphics,item));
            CheckInk(image,icon,1);
        }
    }

    // On the symmetry axis the two crests and the dot form three separate runs.
    static void CheckInk(Bitmap image,Rectangle icon,float opacity) {
        int background=image.GetPixel(icon.Left-2,icon.Top+icon.Height/2).R;
        int contrast=Math.Abs(Theme.Text.R-background);
        var runs=new List<int>();
        int x=icon.Left+icon.Width/2;
        for(int y=icon.Top;y<icon.Bottom;y++) {
            int difference=Math.Abs(image.GetPixel(x,y).R-background);
            bool ink=difference>Math.Max(3,contrast*opacity*0.45);
            if(ink!=(runs.Count%2==1))runs.Add(y);
        }
        if(opacity==0 && runs.Count==0)return;
        if(opacity==0 || runs.Count!=6)throw new Exception("Wi-Fi icon lost a band, touched the edge, or remained visible after fade at "+icon.Width+"px.");
        int betweenArcs=runs[2]-runs[1],beforeDot=runs[4]-runs[3];
        if(Math.Abs(betweenArcs-beforeDot)>Math.Ceiling(icon.Width/32f))
            throw new Exception("Wi-Fi icon at "+icon.Width+"px has unbalanced gaps: "+betweenArcs+" and "+beforeDot+"px.");
        if(runs[5]-runs[4]<Math.Floor(icon.Width*0.13))
            throw new Exception("Wi-Fi dot is too small at "+icon.Width+"px.");
    }
}
