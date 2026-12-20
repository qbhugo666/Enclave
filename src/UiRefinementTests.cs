using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

static class UiRefinementTests {
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run(MainWindow host,EdgeChrome chrome) {
        var title=(Panel)typeof(MainWindow).GetField("titleBar",Fields).GetValue(host);
        Rectangle original=host.Bounds;Size minimum=host.MinimumSize;
        try {
            host.Width=UiMetrics.Px(400);chrome.Layout();
            foreach(Control item in title.Controls)if(item is ChromeButton){
                if(item.Width<UiMetrics.Px(40) || item.Height<UiMetrics.Px(40) || !title.ClientRectangle.Contains(item.Bounds))throw new Exception("Caption target is undersized or outside its strip");
            }
            typeof(MainWindow).GetMethod("BuildMenu",Fields).Invoke(host,null);
            var menu=(ContextMenuStrip)typeof(MainWindow).GetField("menu",Fields).GetValue(host);
            if(menu.Items.Count>10)throw new Exception("Settings menu is overloaded");
            ToolStripMenuItem fit=null,more=null;
            foreach(ToolStripItem item in menu.Items){if(item.Text=="适合当前屏幕")fit=item as ToolStripMenuItem;if(item.Text=="更多设置")more=item as ToolStripMenuItem;}
            if(fit==null || more==null || more.DropDownItems.Count<5)throw new Exception("Screen fit or advanced options missing");
            foreach(ToolStripItem item in menu.Items)if(!(item is ToolStripSeparator)&&item.Height<UiMetrics.Px(40))throw new Exception("Menu rows are undersized");
            menu.PerformLayout();using(var image=new Bitmap(menu.Width,menu.Height))menu.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
            fit.PerformClick();Rectangle area=Screen.FromControl(host).WorkingArea;
            if(!area.Contains(host.Bounds))throw new Exception("Fit menu lets fully revealed controls leave the screen");
            if(chrome.PhoneBounds.Height+chrome.ReservedHeight!=host.Height)throw new Exception("Fit menu omitted the control bars");
            Console.WriteLine("PASS: DPI-scaled caption targets, compact icon menu and actual fit-menu integration.");
        } finally {host.MinimumSize=minimum;host.Bounds=original;}
    }
}
