using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

static class ConnectionGuideTests {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

    public static void Run() {
        string directory=Path.Combine(Path.GetTempPath(),"Enclave-guide-tests-"+Guid.NewGuid().ToString("N"));
        bool originalTheme=Theme.Dark;
        try {
            using(var host=new MainWindow(directory){ShowInTaskbar=false,Opacity=0}) {
                var page=(ConnectionHome)typeof(MainWindow).GetField("connectionHome",Private).GetValue(host);
                Open(host,MenuItem(host).PerformClick,guide=>{
                    Check(Option(guide,"GuideAndroid").Checked&&Option(guide,"GuideUsb").Checked,"Help did not open on the default Android connection");
                    CheckGuide(guide);
                });
                Check(!page.Platform.HasValue&&!page.SelectedMode.HasValue,"Reading the guide changed the home selection");

                Theme.Dark=true;
                page.ShowTransports(PhonePlatform.Android);
                page.ShowPairing();
                page.Pairing.CodeInput.Text="012345";
                Open(host,()=>ClickLink(page.Pairing.Guide),guide=>{
                    Check(Option(guide,"GuideAndroid").Checked&&Option(guide,"GuideWireless").Checked,"Pairing help opened the wrong guide");
                    Check(guide.BackColor==Theme.Surface&&Find<RichTextBox>(guide,"GuideSteps").BackColor==Theme.Card,"Help ignored the dark palette");
                });
                Check(page.PairingActive&&page.Pairing.CodeInput.Text=="012345","Reading the guide interrupted pairing");

                page.ShowTransports(PhonePlatform.Ios);
                page.BeginConnecting(ConnectionMode.Wireless);
                Open(host,MenuItem(host).PerformClick,guide=>{
                    Check(Option(guide,"GuideIphone").Checked&&Option(guide,"GuideWireless").Checked,"Menu help ignored the current iPhone connection");
                    Check(Find<RichTextBox>(guide,"GuideSteps").Text.Contains("Enclave iOS"),"iPhone wireless guide did not show the receiver name");
                });
                Check(page.Connecting&&page.SelectedMode==ConnectionMode.Wireless,"Reading the guide canceled the current connection");

                Check(typeof(MainWindow).GetField("iosWorkspace",Private).GetValue(host)==null,"Opening help created the iPhone workspace");
                var ios=host.EnsureIosWorkspace();
                ios.Size=new Size(UiMetrics.Px(290),UiMetrics.Px(540));
                ios.Begin(ConnectionMode.Usb);
                var iphoneHelp=(LinkLabel)typeof(IosWorkspace).GetField("guide",Private).GetValue(ios);
                Check(iphoneHelp.Height==UiMetrics.Px(42)&&iphoneHelp.Parent.ClientRectangle.Contains(iphoneHelp.Bounds),"iPhone setup hides its help link");
                Open(host,()=>ClickLink(iphoneHelp),guide=>{
                    Check(Option(guide,"GuideIphone").Checked&&Option(guide,"GuideUsb").Checked,"Cable setup help opened the wireless guide");
                });
            }
        } finally {
            Theme.Dark=originalTheme;
            if(Directory.Exists(directory))Directory.Delete(directory);
        }
        Console.WriteLine("PASS: menu and both setup links open the themed guide; device, transport and brand controls update the steps without changing the connection.");
    }

    static void CheckGuide(ConnectionGuide guide) {
        var branded=Find<ComboBox>(guide,"GuideBrand");
        var steps=Find<RichTextBox>(guide,"GuideSteps");
        Check(branded.Visible&&branded.Items.Count==7&&steps.ReadOnly&&steps.WordWrap,"Guide brand selector or readable step area is missing");
        branded.SelectedIndex=branded.Items.IndexOf("OPPO");
        Check(steps.Text.Contains("系统与更新")&&steps.Text.Contains("7 次")&&steps.Text.Contains("USB 调试"),"OPPO guide is missing the current developer or USB path");
        Option(guide,"GuideWireless").PerformClick();
        Check(steps.Text.Contains("使用配对码配对设备")&&steps.Text.Contains("用数据线设置"),"Android wireless guide omitted pairing or the cable fallback");
        branded.SelectedIndex=branded.Items.IndexOf("vivo / iQOO");
        Check(steps.Text.Contains("软件版本号")&&steps.Text.Contains("系统管理"),"vivo guide did not replace the OPPO path");
        Option(guide,"GuideIphone").PerformClick();
        Check(!branded.Visible&&steps.Text.Contains("屏幕镜像")&&steps.Text.Contains("用数据线设置"),"iPhone wireless guide omitted mirror or first setup steps");
        Option(guide,"GuideUsb").PerformClick();
        Check(steps.Text.Contains("信任此电脑")&&steps.Text.Contains("开发者模式")&&steps.Text.Contains("USB 采集驱动")&&!steps.Text.Contains("屏幕镜像"),
            "iPhone cable guide confuses USB video with AirPlay or loses trust instructions");
        guide.Size=guide.MinimumSize;guide.PerformLayout();
        var close=Find<Button>(guide,"GuideClose");
        Check(steps.Height>UiMetrics.Px(60)&&guide.ClientRectangle.Contains(guide.RectangleToClient(steps.RectangleToScreen(steps.ClientRectangle)))
            &&guide.ClientRectangle.Contains(guide.RectangleToClient(close.RectangleToScreen(close.ClientRectangle))),"Help body or close button escaped the compact dialog");
        foreach(string name in new[]{"GuideAndroid","GuideIphone","GuideUsb","GuideWireless"}) {
            var button=Option(guide,name);
            Check(button.Height>=UiMetrics.Px(36)&&button.Parent.ClientRectangle.Contains(button.Bounds)
                &&button.Parent.Parent.ClientRectangle.Contains(button.Parent.Bounds),"A guide choice is clipped by its group");
        }
    }

    static ToolStripMenuItem MenuItem(MainWindow host) {
        typeof(MainWindow).GetMethod("BuildMenu",Private).Invoke(host,null);
        var menu=(ContextMenuStrip)typeof(MainWindow).GetField("menu",Private).GetValue(host);
        return menu.Items.OfType<ToolStripMenuItem>().Single(item=>item.Text=="使用教程"&&item.Enabled);
    }
    static void Open(MainWindow host,Action click,Action<ConnectionGuide> verify) {
        bool opened=false;Exception failure=null;
        using(var timer=new Timer {Interval=20}) {
            timer.Tick+=(s,e)=>{
                var modal=Application.OpenForms.Cast<Form>().FirstOrDefault(form=>form!=host&&form.Modal);
                if(modal==null)return;
                timer.Stop();
                try {
                    var guide=modal as ConnectionGuide;
                    Check(guide!=null&&guide.Owner==host,"Help did not open as a dialog owned by Enclave");
                    opened=true;verify(guide);
                } catch(Exception error){failure=error;}
                finally {modal.DialogResult=DialogResult.Cancel;}
            };
            timer.Start();
            click();
        }
        if(failure!=null)throw failure;
        Check(opened,"The help entry did not open a guide");
    }
    static void ClickLink(LinkLabel link) {
        typeof(LinkLabel).GetMethod("OnLinkClicked",Private).Invoke(link,new object[]{new LinkLabelLinkClickedEventArgs(link.Links[0])});
    }
    static RadioButton Option(ConnectionGuide guide,string name){return Find<RadioButton>(guide,name);}
    static T Find<T>(ConnectionGuide guide,string name) where T:Control {return (T)guide.Controls.Find(name,true).Single();}
    static void Check(bool valid,string message){if(!valid)throw new Exception(message);}
}
