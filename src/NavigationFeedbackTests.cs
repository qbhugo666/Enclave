using System;
using System.Drawing;
using System.Windows.Forms;

static class NavigationFeedbackTests {
    public static void Run(){
        bool original=Theme.Dark;
        try {foreach(bool dark in new[]{false,true}) {
            Theme.Dark=dark;
            using(var button=new NavigationButton {Size=new Size(120,42),Symbol=0,FlatStyle=FlatStyle.Flat,BackColor=Theme.Surface,ForeColor=Theme.Text}) {
                button.FlatAppearance.BorderSize=0;button.NotifyDefault(true);
                using(var bitmap=new Bitmap(button.Width,button.Height)) {
                    button.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                    for(int x=0;x<bitmap.Width;x++)if(bitmap.GetPixel(x,0).ToArgb()!=Theme.Surface.ToArgb()||bitmap.GetPixel(x,bitmap.Height-1).ToArgb()!=Theme.Surface.ToArgb())throw new Exception("Navigation default-state horizontal border remained");
                    for(int y=0;y<bitmap.Height;y++)if(bitmap.GetPixel(0,y).ToArgb()!=Theme.Surface.ToArgb()||bitmap.GetPixel(bitmap.Width-1,y).ToArgb()!=Theme.Surface.ToArgb())throw new Exception("Navigation default-state vertical border remained");
                }
            }
        }}finally{Theme.Dark=original;}
        Console.WriteLine("PASS: navigation default-state border absent in light and dark rendering.");
    }
}
