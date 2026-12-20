using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class IosWorkspaceTests {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static void Event(Control control,string name,object arg){typeof(Control).GetMethod(name,Private).Invoke(control,new[]{arg});}
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam);
    static string Enc(string value){return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));}
    public static void Run() {
        foreach(bool dark in new[]{false,true}) using(var owner=new Form()) using(var page=new IosWorkspace()) {
            Theme.Dark=dark;page.Size=new Size(440,980);page.CreateControl();page.Begin(ConnectionMode.Usb);
            var commands=new List<string>();page.Command+=commands.Add;
            page.Accept("DEVICES 3 "+Enc("测试 iPhone"));
            var choices=(FlowLayoutPanel)typeof(IosWorkspace).GetField("choices",Private).GetValue(page);
            Check(choices.Controls.Count==1,"USB device not represented in Enclave");
            ((Button)choices.Controls[0]).PerformClick();
            Check(commands.Contains("SELECT 3 0"),"Device button lost snapshot revision or selected another route");
            page.Accept("USB_CAPTURE_PREPARING");
            var note=(Label)typeof(IosWorkspace).GetField("note",Private).GetValue(page);
            Check(note.Text.Contains("Windows")&&!choices.Enabled,"Cable setup did not explain the pending authorization or accepted a second selection");
            page.Accept("APPLE_SUPPORT");
            Check(choices.Controls.Count==1&&choices.Controls[0].Text=="安装连接组件","Cable preflight lost the Apple support recovery action");
            page.FinishAppleSupport(0);
            page.Accept("DEVICES 4 "+Enc("测试 iPhone"));
            ((Button)choices.Controls[0]).PerformClick();
            Check(commands.Contains("SELECT 4 0"),"Apple support recovery blocked the refreshed USB device.");
            page.Accept("ERROR "+Enc("测试连接失败"));Check(page.LastError=="测试连接失败","Engine failure was hidden");
            page.Begin(ConnectionMode.Wireless);page.Accept("STREAM 1170 2532");page.ShowPairing();
            Check(commands.Contains("BLUETOOTH"),"Pairing button does not reach engine");
            page.Accept("CLIENTS 7 "+Enc("我的 iPhone"));((Button)choices.Controls[0]).PerformClick();
            Check(commands.Contains("BIND 7 0"),"Bluetooth button lost selected client snapshot");
            page.Accept("CONTROL 1");Check(page.Controlled,"Acknowledged control was not enabled");
            page.Accept("CONTROL 0");Check(!page.Controlled,"Disconnected Bluetooth retained input permission");
            page.Begin(ConnectionMode.Usb);using(var bitmap=new Bitmap(page.Width,page.Height))page.DrawToBitmap(bitmap,page.ClientRectangle);
        }
        using(var input=new IosVideoSurface()) {
            var commands=new List<string>();input.Command+=commands.Add;
            Event(input,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,10,10,0));Check(commands.Count==0,"Unpaired iOS accepted mouse");
            input.Controlled=true;
            var wheel=new IntPtr(unchecked((int)0xFF880000));
            foreach(int message in new[]{0x20A,0x20E})SendMessage(input.Handle,message,wheel,IntPtr.Zero);
            Check(commands.Count==0,"Rotating the wheel reached the iOS engine");
            Event(input,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,10,10,0));
            int commandCount=commands.Count;
            foreach(int message in new[]{0x20A,0x20E})SendMessage(input.Handle,message,wheel,IntPtr.Zero);
            Check(commands.Count==commandCount,"Rotating the wheel altered the active iOS drag");
            Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.Left,0,10,40,0));
            Event(input,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,10,40,0));
            Check(commands.Contains("MOUSE 0 15 1 0"),"iOS default speed must reduce 30 pixels to 15 HID units");
            Check(commands.Contains("MOUSE 0 0 1 0")&&commands.Contains("MOUSE 0 0 0 0"),"iOS drag lost press/release");
            Event(input,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,10,10,0));input.Release();Check(commands[commands.Count-1]=="RELEASE","Focus cancellation left a held mouse");
            Check(IosVideoSurface.Usage(Keys.Down)==81&&IosVideoSurface.Usage(Keys.A)==4,"Keyboard HID mapping mismatch");
            using(var speedMenu=input.CreateSpeedMenu()) {
                for(int setting=0;setting<3;setting++) {
                    input.Release();commands.Clear();((ToolStripMenuItem)speedMenu.DropDownItems[setting]).PerformClick();
                    Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,0,0,0));
                    for(int x=1;x<=4;x++)Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,x,0,0));
                    int total=0;foreach(string command in commands)if(command.StartsWith("MOUSE "))total+=int.Parse(command.Split(' ')[1]);
                    Check(total==new[]{1,2,4}[setting],"Speed menu did not apply or small moves were lost");
                    for(int x=3;x>=0;x--)Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,x,0,0));
                    total=0;foreach(string command in commands)if(command.StartsWith("MOUSE "))total+=int.Parse(command.Split(' ')[1]);
                    Check(total==0,"Reverse motion accumulated drift");
                }
                ((ToolStripMenuItem)speedMenu.DropDownItems[0]).PerformClick();input.Release();commands.Clear();
                Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,0,0,0));
                Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,3,0,0));
                input.Release();commands.Clear();
                Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,100,0,0));
                Event(input,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,101,0,0));
                Check(commands.Count==0,"Released session leaked fractional motion or jumped on reentry");
            }
        }
        Console.WriteLine("PASS: Enclave iOS device/binding buttons, stream/error state, selected snapshot, input gating and complete drag/release.");
        using(var page=new IosWorkspace()) {
            page.Begin(ConnectionMode.Usb);page.Accept("STREAM 1170 2532");page.Accept("TOUCH_CONTROL 1 1");
            page.Surface.Dock=DockStyle.None;page.Surface.Size=new Size(201,401);var sent=new List<string>();page.Command+=sent.Add;
            Event(page.Surface,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,100,200,0));
            Event(page.Surface,"OnMouseMove",new MouseEventArgs(MouseButtons.Left,0,200,400,0));
            Event(page.Surface,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,200,400,0));
            Check(sent.Contains("TOUCH down 0.5 0.5")&&sent.Contains("TOUCH move 1 1")&&sent.Contains("TOUCH up 1 1"),"Absolute pointer must hit the normalized target instead of sending relative deltas: "+string.Join(";",sent.ToArray()));
            Check(!sent.Exists(v=>v.StartsWith("MOUSE ")),"Absolute control leaked into Bluetooth");
            sent.Clear();Event(page.Surface,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,50,100,0));page.Surface.Release();
            Check(sent.Contains("TOUCH up 0.25 0.25"),"Focus loss left a touch held");
            sent.Clear();page.Accept("TOUCH_CONTROL 1 0");Event(page.Surface,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,100,200,0));
            Check(!sent.Exists(v=>v.StartsWith("TOUCH down")),"Unready touch accepted input");
        }
        CheckConnectionFlow();
        CheckDirectDisplay();
    }
    static void CheckDirectDisplay() {
        foreach(bool dark in new[]{false,true})using(var page=new IosWorkspace()) {
            Theme.Dark=dark;page.Size=new Size(328,610);page.CreateControl();
            var sent=new List<string>();page.Command+=sent.Add;
            var choices=(FlowLayoutPanel)typeof(IosWorkspace).GetField("choices",Private).GetValue(page);
            page.Begin(ConnectionMode.Wireless);
            page.Accept("DIRECT_OFFER setup");
            Check(sent.Count==0&&choices.Controls.Count==2,"Fresh wireless setup launched an unselected device");
            ((Button)choices.Controls[0]).PerformClick();
            page.Accept("TOUCH_DEVICES 1 "+Enc("iPhone A")+" "+Enc("iPhone B"));
            ((Button)choices.Controls[1]).PerformClick();
            Check(sent.Contains("DIRECT_SETUP 1 AUTO")&&sent.Contains("TOUCH_BIND 1 1"),"Unmirrored USB setup lost selection");
            page.Accept("DIRECT_PREPARED 1");page.Accept("TOUCH_CONTROL 1 1");page.Accept("STREAM 100 200");
            Check(!page.Controlled&&!page.Streaming,"Blind touch before a verified frame");
            page.Accept("DIRECT_STREAM 1 100 200");
            Check(page.Controlled&&page.Streaming&&page.Direct&&page.CanGoBack,"Verified wireless image lost precise input");
            page.ToggleMirror();page.Accept("MIRROR_NOTICE 1 listening");
            page.Accept("MIRROR_OPTIONS 1 2 "+Enc("iPhone B"));
            Check(!page.Controlled&&sent.Contains("MIRROR_LISTEN 1"),"Mirror confirmation allowed blind control");
            ((Button)choices.Controls[0]).PerformClick();
            Check(sent.Contains("MIRROR_SELECT 1 2 0"),"Wrong mirror selection");
            page.Accept("MIRROR_STREAM 1 100 200");
            Check(page.Controlled&&!page.Direct&&!sent.Exists(s=>s.StartsWith("TOUCH_LIST")),"AirPlay upgrade restarted input");
            page.End();sent.Clear();
            page.Begin(ConnectionMode.Wireless);page.Accept("DIRECT_OFFER saved");
            Check(sent.Contains("DIRECT_START 1 AUTO"),"Saved target required another selection");
            page.Accept("TOUCH_ERROR 1 "+Enc("未收到画面")+" retry");
            ((Button)choices.Controls[0]).PerformClick();
            page.Accept("DIRECT_STREAM 1 100 200");
            Check(!page.Controlled&&!page.Streaming&&sent.Contains("DIRECT_START 2 AUTO WAKE"),"Retired frame took over retry");
            page.Accept("DIRECT_LOCKED 2");
            Check(!page.Controlled&&!page.Streaming,"A lock status enabled blind input");
            var note=(Label)typeof(IosWorkspace).GetField("note",Private).GetValue(page);
            var heading=(Label)typeof(IosWorkspace).GetField("heading",Private).GetValue(page);
            Check(heading.Text=="iPhone 已锁定"&&note.Text.Contains("解锁后"),"Lock state did not update the existing page");
            Check(TextRenderer.MeasureText(note.Text,note.Font,new Size(note.Width,int.MaxValue),
                TextFormatFlags.WordBreak|TextFormatFlags.NoPadding).Height<=note.Height,"Lock hint clipped at narrow width");
            page.Accept("DIRECT_STREAM 2 100 200");
            page.Accept("TOUCH_ERROR 2 "+Enc("画面已断开")+" retry");
            Check(!page.Streaming&&!page.Controlled&&choices.Controls.Count==3,"Lost display retained input");
            ((Button)choices.Controls[2]).PerformClick();
            Check(sent.Contains("AIRPLAY"),"AirPlay fallback lost");
            page.Accept("AIRPLAY_ACTIVE");page.Accept("DEVICES 4 "+Enc("iPhone"));
            Check(sent.Contains("SELECT 4 0"),"Legacy AirPlay selection was not restored");
            page.End();page.Accept("DIRECT_OFFER saved");page.Accept("DIRECT_STREAM 2 100 200");
            Check(!page.Controlled&&!page.Streaming,"Closed page accepted late frame");
            sent.Clear();page.Begin(ConnectionMode.Wireless,true);page.Accept("DIRECT_OFFER saved");
            Check(sent.Contains("DIRECT_START 1 AUTO WAKE"),"Explicit wireless card did not request wake");
            page.End();
        }
        Console.WriteLine("PASS: foreground-free wireless card events, USB identity, first frame gating, AirPlay upgrade and stale frame rejection.");
    }
    static void CheckConnectionFlow() {
        using(var page=new IosWorkspace()) {
            page.Size=new Size(330,640);page.CreateControl();
            var sent=new List<string>();page.Command+=sent.Add;
            var choices=(FlowLayoutPanel)typeof(IosWorkspace).GetField("choices",Private).GetValue(page);
            var back=(Button)typeof(IosWorkspace).GetField("back",Private).GetValue(page);
            int installs=0;page.AppleSupportRequested+=()=>installs++;
            page.Begin(ConnectionMode.Wireless);
            page.Accept("DEVICES 1 "+Enc("iPhone 1")+" "+Enc("iPhone 2"));
            Check(choices.Controls.Count==2&&!sent.Exists(s=>s.StartsWith("SELECT")),"Multiple mirror sources require an explicit choice");
            page.Accept("DEVICES 2 "+Enc("iPhone"));
            Check(sent.Contains("SELECT 2 0"),"A single sender did not connect directly");
            page.Accept("STREAM 1170 2532");page.Accept("STREAM 2532 1170");
            Check(sent.FindAll(s=>s=="TOUCH_LIST wireless 1").Count==1,"The first frame must start wireless control only once");
            Check(!page.Controlled,"Missing acknowledgement enabled controls");

            page.Accept("TOUCH_ERROR 1 "+Enc("请接上数据线")+" setup");
            Check(choices.Controls.Count==1,"Unpaired setup should show one primary action");
            ((Button)choices.Controls[0]).PerformClick();
            Check(sent.Contains("TOUCH_LIST usb 2"),"Cable setup action did not reach the engine");
            page.Accept("APPLE_SUPPORT 2");
            Check(choices.Controls.Count==1&&installs==0,"Missing Apple support must require an explicit action");
            ((Button)choices.Controls[0]).PerformClick();
            Check(installs==1,"Install button did not request bundled support");
            page.FinishAppleSupport(21);
            Check(choices.Controls.Count==2&&!page.Controlled,"No Store recovery on missing package");
            ((Button)choices.Controls[0]).PerformClick();
            page.FinishAppleSupport(22);
            Check(installs==2&&choices.Controls.Count==1&&!page.Controlled,"A registered app with a stopped service was treated as ready");
            ((Button)choices.Controls[0]).PerformClick();
            Check(installs==3,"Repair did not dispatch a new attempt");
            page.FinishAppleSupport(0);
            Check(sent.Contains("TOUCH_LIST usb 3"),"Successful install did not resume the same setup");
            page.Accept("TOUCH_DEVICES 3 "+Enc("iPhone 1")+" "+Enc("iPhone 2"));
            ((Button)choices.Controls[1]).PerformClick();
            Check(sent.Contains("TOUCH_BIND 3 1"),"Cable setup ignored the confirmed identity");
            page.Accept("TOUCH_CONTROL 3 1");
            Check(page.Controlled&&page.CanGoBack&&!sent.Contains("TOUCH_CANCEL 3")&&!sent.Contains("TOUCH_LIST wireless 4"),
                "Working USB control was discarded before Wi-Fi availability was known");
            page.Accept("TOUCH_CONTROL 3 1");
            page.Accept("TOUCH_ERROR 3 "+Enc("数据线断开")+" retry");
            Check(!page.Controlled&&sent.Contains("TOUCH_CANCEL 3")&&sent.Contains("TOUCH_LIST wireless 4"),
                "Lost USB did not resume the same mirror over Wi-Fi");
            page.Accept("TOUCH_CONTROL 3 0");page.Accept("TOUCH_CONTROL 3 1");page.Accept("CONTROL 1");
            Check(!page.Controlled&&sent.FindAll(s=>s=="TOUCH_LIST wireless 4").Count==1,"Late or unrelated control changed the handoff");
            page.Accept("TOUCH_CONTROL 4 1");
            Check(page.Controlled&&page.CanGoBack,"Confirmed wireless control did not enable the navigation route");

            page.Accept("TOUCH_ERROR 4 "+Enc("无线连接断开")+" retry");
            Check(!page.Controlled&&choices.Controls.Count==3,"Disconnect must expose retry, setup and a known-device cable fallback");
            ((Button)choices.Controls[2]).PerformClick();
            Check(sent.Contains("TOUCH_LIST tethered 5"),"Cable fallback must reuse the confirmed identity");
            page.Accept("TOUCH_CONTROL 5 1");
            page.ShowPairing();page.Accept("CLIENTS 1 "+Enc("iPhone"));back.PerformClick();
            Check(sent.Contains("BLUETOOTH_STOP")&&!page.Controlled,"Leaving Bluetooth setup must stop its listener");
            page.End();
            page.Accept("TOUCH_CONTROL 5 1");
            Check(!page.Controlled,"A stale event re-enabled a closed session");
        }
        Console.WriteLine("PASS: one-step iOS mirroring, inline support, explicit first USB binding, automatic wireless handoff, recovery and stale-event rejection.");
    }
}
