using System;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Threading;
using System.Threading.Tasks;

static class ConnectionHomeTests {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run() {
        foreach(bool dark in new[]{false,true})foreach(var platform in new[]{PhonePlatform.Android,PhonePlatform.Ios})foreach(var mode in new[]{ConnectionMode.Usb,ConnectionMode.Wireless}) {
            Theme.Dark=dark;
            var preferences=new Preferences {DarkMode=dark,Connection=2,WirelessAddress="192.168.50.20:5555",WirelessIdentity="TEST_PHONE"};
            using(var page=new ConnectionHome(preferences) {Dock=DockStyle.None,Size=new Size(440,980)}) {
                page.CreateControl();
                if(page.Platform.HasValue||page.SelectedMode.HasValue||page.AutoConnect.Visible||page.Wired.AccessibleName!="Android"||page.Wireless.AccessibleName!="iPhone / iPad")
                    throw new Exception("Startup skipped the platform picker or mixed the two steps");
                (platform==PhonePlatform.Android?page.Wired:page.Wireless).PerformClick();
                if(page.Platform!=platform||page.SelectedMode.HasValue||!page.BackToPlatforms.Visible)
                    throw new Exception("Platform card did not open the corresponding connection choices");
                if(page.Wired.Bounds.IntersectsWith(page.Wireless.Bounds) || !page.ClientRectangle.Contains(page.Wireless.Bounds))throw new Exception("Connection rows overlap or leave the viewport");
                if(page.Wired.AccessibleName!="有线连接" || page.Wireless.AccessibleName!="无线连接")throw new Exception("Connection choices not accessible");
                Check(string.IsNullOrEmpty(page.Wired.AccessibleDescription)&&string.IsNullOrEmpty(page.Wireless.AccessibleDescription),"Transport cards retained redundant subtitles");
                if(page.AutoConnect.Checked || !page.ClientRectangle.Contains(page.AutoConnect.Bounds))throw new Exception("Auto-connect is not opt-in or leaves the viewport");
                Check(page.Pairing==null,"Pairing form allocated before first wireless setup");
                using(var canvas=new Bitmap(page.Width,page.Height))page.DrawToBitmap(canvas,page.ClientRectangle);
                int selected=0;page.ConnectionChosen+=(s,e)=>selected++;
                (mode==ConnectionMode.Usb?page.Wired:page.Wireless).PerformClick();
                (mode==ConnectionMode.Usb?page.Wireless:page.Wired).PerformClick();
                if(selected!=1 || page.SelectedMode!=mode)throw new Exception("Repeated input can launch multiple sessions");
                Rectangle before=page.Bounds;page.BeginConnecting(mode);
                for(int i=0;i<=18;i++){page.Advance(i/18f);if(page.Bounds!=before)throw new Exception("Transition moved/resized the phone page");}
                if(page.ConnectingBounds.Left!=page.CancelBounds.Left||page.ConnectingBounds.Width!=page.CancelBounds.Width||page.ConnectingBounds.Bottom>=page.CancelBounds.Top)throw new Exception("Connecting state and cancel do not share a centered column");
                page.ResetChoice("连接暂不可用，请重试。");
                if(page.SelectedMode.HasValue || page.Connecting || !page.Wired.Enabled || !page.Wireless.Enabled)throw new Exception("Failure/cancel cannot return to choice");
                if(page.ErrorMessage.Length==0 || !page.ClientRectangle.Contains(page.ErrorBounds) || !page.ClientRectangle.Contains(page.ExportBounds) || page.ErrorBounds.IntersectsWith(page.Wired.Bounds) || page.ExportBounds.Bottom>=page.Wired.Top)
                    throw new Exception("Failure reason/export is hidden or overlaps the connection choices");
                page.Finish();if(page.Visible)throw new Exception("Ready page still covers video");
                page.ResetChoice();if(!page.Visible || page.Connecting || !page.AutoConnect.Visible)throw new Exception("Home does not restore after a completed connection");
                page.BackToPlatforms.PerformClick();
                if(page.Platform.HasValue||page.AutoConnect.Visible)throw new Exception("Back did not restore the platform picker");
            }
        }
        string directory=Path.Combine(Path.GetTempPath(),"Enclave-home-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        try {
            var stored=new Preferences {Connection=2,WirelessAddress="192.168.50.20:5555",WirelessIdentity="TEST_PHONE",CornerWidth=1080,CornerHeight=2400,CornerRadii=new[]{100,100,100,100}};
            using(var output=File.Create(Path.Combine(directory,"settings.xml")))new XmlSerializer(typeof(Preferences)).Serialize(output,stored);
            using(var host=new MainWindow(directory)) {
                var page=(ConnectionHome)typeof(MainWindow).GetField("connectionHome",Private).GetValue(host);
                var video=(Panel)typeof(MainWindow).GetField("video",Private).GetValue(host);
                if(page.Parent!=video || !(bool)typeof(MainWindow).GetField("awaitingChoice",Private).GetValue(host))throw new Exception("Startup is not inside the existing video viewport");
                typeof(MainWindow).GetMethod("StartMirror",Private).Invoke(host,null);
                if(typeof(MainWindow).GetField("mirror",Private).GetValue(host)!=null || typeof(MainWindow).GetField("connectionWork",Private).GetValue(host)!=null)throw new Exception("Saved preference bypassed explicit choice");
                var corners=(PhoneCorners)typeof(MainWindow).GetField("phoneCorners",Private).GetValue(host);
                if(corners==null || corners.Radii[0]!=100)throw new Exception("Cached phone outline not restored before selection");
                var preferences=(Preferences)typeof(MainWindow).GetField("prefs",Private).GetValue(host);
                if(host.AutomaticConnection.HasValue)throw new Exception("Old profiles were silently opted into auto-connect");
                preferences.AutoConnectLast=true;
                if(host.AutomaticConnection!=ConnectionMode.Wireless)throw new Exception("Remembered wireless choice not used for auto-connect");
                preferences.Connection=1;if(host.AutomaticConnection!=ConnectionMode.Usb)throw new Exception("Remembered USB choice not used for auto-connect");
                preferences.Platform=(int)PhonePlatform.Ios;preferences.IosConnection=(int)ConnectionMode.Wireless;
                if(host.AutomaticConnection!=ConnectionMode.Wireless||preferences.Connection!=1)throw new Exception("iOS preference replaced the Android transport");
                page.AutoConnect.Checked=true;
                if(!Preferences.Load(directory).AutoConnectLast)throw new Exception("Auto-connect checkbox was not saved");
                using(var pending=new CancellationTokenSource()) {
                    typeof(MainWindow).GetField("connectionWork",Private).SetValue(host,pending);
                    typeof(MainWindow).GetField("awaitingChoice",Private).SetValue(host,false);
                    page.ShowTransports(PhonePlatform.Android);page.BeginConnecting(ConnectionMode.Wireless);
                    typeof(MainWindow).GetMethod("ReturnToHome",Private).Invoke(host,null);
                    if(!pending.IsCancellationRequested || !(bool)typeof(MainWindow).GetField("awaitingChoice",Private).GetValue(host) || page.Connecting)
                        throw new Exception("Return home did not cancel the pending connection");
                    if(!preferences.AutoConnectLast)throw new Exception("Return home unexpectedly changed the auto-connect preference");
                }
                page.ShowTransports(PhonePlatform.Ios);
                typeof(MainWindow).GetMethod("SelectConnection",Private).Invoke(host,new object[]{ConnectionMode.Usb});
                string failure=(string)typeof(MainWindow).GetField("lastFailure",Private).GetValue(host);
                if(page.Platform!=PhonePlatform.Ios||!failure.Contains("iPhone 组件")||
                    typeof(MainWindow).GetField("mirror",Private).GetValue(host)!=null||typeof(MainWindow).GetField("connectionWork",Private).GetValue(host)!=null)
                    throw new Exception("Unavailable iOS component lost the transport screen or entered the Android session");
                host.DrainLog();
            }
            File.WriteAllText(Path.Combine(directory,"settings.xml"),"<Preferences><Connection>0</Connection><Quality>2</Quality></Preferences>");
            var migrated=Preferences.Load(directory);if(migrated.Connection!=1 || migrated.Quality!=2 || migrated.Platform!=(int)PhonePlatform.Android)throw new Exception("Old settings did not default to Android");
        } finally {File.Delete(Path.Combine(directory,"settings.xml"));File.Delete(Path.Combine(directory,"last-session.log"));Directory.Delete(directory);}
        if(PhoneCorners.FromCache(10,10,new[]{50,50,50,50})!=null)throw new Exception("Invalid cached corner accepted");
        Theme.Dark=false;
        foreach(var size in new[]{new Size(320,600),new Size(440,980),new Size(600,1300)})using(var page=new ConnectionHome(new Preferences()) {Dock=DockStyle.None,Size=size}) {
            page.CreateControl();page.ShowTransports(PhonePlatform.Android);page.BeginConnecting(ConnectionMode.Wireless);page.Advance(1);
            page.ResetChoice("无线连接被拒绝。\n请保持数据线连接后重试。");
            if(!page.ClientRectangle.Contains(page.ErrorBounds)||!page.ClientRectangle.Contains(page.ExportBounds)||page.ExportBounds.Bottom>=page.Wired.Top)
                throw new Exception("Wireless failure diagnosis is clipped on a compact home");
            using(var bitmap=new Bitmap(page.Width,page.Height))page.DrawToBitmap(bitmap,page.ClientRectangle);
        }
        using(var tiny=new ConnectionHome(new Preferences()) {Dock=DockStyle.None,Size=new Size(288,216)}) {
            tiny.CreateControl();tiny.ShowTransports(PhonePlatform.Ios);tiny.ResetChoice("无线连接被拒绝。\n请保持数据线连接后重试。");
            if(tiny.AutoScrollMinSize.Height<=tiny.Height)throw new Exception("Tiny home clips retry controls without a scrolling fallback");
            tiny.AutoScrollPosition=new Point(0,tiny.AutoScrollMinSize.Height);
            if(tiny.Wireless.Bottom>tiny.ClientSize.Height)throw new Exception("Tiny home cannot reveal its wireless retry choice");
        }
        using(var compact=new ConnectionHome(new Preferences()) {Dock=DockStyle.None,Size=new Size(288,240)}) {
            compact.CreateControl();compact.ShowTransports(PhonePlatform.Android);
            compact.ShowPairing("请填写手机显示的地址。",true,true);
            var form=compact.Pairing;
            Check(form.AutoScrollMinSize.Height>form.Height&&form.AddressInput.Visible,"Compact setup did not expose its address fallback and scroll range");
            form.AutoScrollPosition=new Point(0,form.AutoScrollMinSize.Height);
            Check(form.Back.Bottom<=form.ClientSize.Height&&form.Cable.Bottom<=form.Back.Top,"Compact setup could not reveal cable and return actions");
        }
        Console.WriteLine("PASS: actual platform/transport buttons, opt-in reconnect, Android migration, iOS error isolation, cancellation and compact layout.");
    }

    internal static void WirelessSetupFlow() {
        const string id="TEST_PHONE",guid="adb-TEST_PHONE-A1b2C3",tls=guid+"._adb-tls-connect._tcp";
        const string pairEndpoint="192.168.50.20:39300",legacy="192.168.50.20:5555",code="031107";
        string directory=Path.Combine(Path.GetTempPath(),"Enclave-inline-pairing-"+Guid.NewGuid().ToString("N"));
        var requests=new ConcurrentQueue<string>();
        var service=new WirelessConnection((args,timeout,token)=>{
            requests.Enqueue(args);
            if(args=="mdns services")return AdbCommandResult.Legacy(guid+" _adb-tls-connect._tcp 192.168.50.20:41789\n");
            if(args=="devices -l")return AdbCommandResult.Legacy(tls+" device transport_id:1\n");
            if(args.EndsWith("getprop persist.adb.wifi.guid"))return AdbCommandResult.Legacy(guid);
            if(args.EndsWith("getprop ro.serialno")||args=="-d get-serialno")return AdbCommandResult.Legacy(id);
            if(args.EndsWith("shell ip -o -4 addr show"))return AdbCommandResult.Legacy("3: wlan0 inet 192.168.50.20/24\n");
            if(args.EndsWith("getprop service.adb.tcp.port"))return AdbCommandResult.Legacy("5555");
            if(args=="connect "+legacy)return AdbCommandResult.Legacy("connected to "+legacy);
            throw new Exception("Unexpected ADB request from inline wireless setup");
        },ip=>true,null,(ms,token)=>token.ThrowIfCancellationRequested(),(address,input,timeout,token)=>{
            Check(address==pairEndpoint&&input==code,"Inline form lost the address or leading zero");
            requests.Enqueue("pair");
            return AdbCommandResult.Legacy("Successfully paired to "+address+" [guid="+guid+"]\n");
        });
        try {
            using(var host=new MainWindow(directory,service) {ShowInTaskbar=false,Opacity=0}) {
                Exception problem=null;
                host.Shown+=(sender,eventArgs)=>host.BeginInvoke(new Action(async ()=>{
                try {
                var page=(ConnectionHome)typeof(MainWindow).GetField("connectionHome",Private).GetValue(host);
                page.Wired.PerformClick();page.AutoConnect.Checked=true;page.Wireless.PerformClick();
                Check(page.PairingActive&&page.Pairing.Visible&&!page.Wireless.Visible&&!page.Pairing.AddressInput.Visible&&requests.IsEmpty,
                    "The first wireless card did not open the code-only page inside the phone window");
                Check(page.Pairing.Cable.Visible&&page.Pairing.Submit.Width==page.Pairing.Cable.Width,"Cable setup is hard to reach or hidden");
                Check(page.Pairing.Guide.Visible&&!page.Pairing.Guide.Bounds.IntersectsWith(page.Pairing.Back.Bounds),"First pairing help is hidden or overlaps Back");
                page.Pairing.Submit.PerformClick();
                Check(requests.IsEmpty,"A blank code reached ADB");
                page.Pairing.CodeInput.Text=code;page.Pairing.Submit.PerformClick();
                await WaitFor(()=>page.PairingActive);
                Check(page.Pairing.AddressInput.Visible&&page.Pairing.CodeInput.Text==code&&page.Pairing.Export.Visible,
                    "Missing pairing discovery dropped the code or the recovery controls");
                Check(!requests.Contains("pair"),"Pairing tried the advertised connection port");
                page.Pairing.AddressInput.Text=pairEndpoint;page.Pairing.Submit.PerformClick();
                await WaitFor(()=>Preferences.Load(directory).WirelessPairingGuid==guid);
                var paired=Preferences.Load(directory);
                Check(paired.WirelessIdentity==id&&paired.AutoConnectLast&&host.AutomaticConnection==ConnectionMode.Wireless,
                    "A completed pairing was not available to automatic reconnect");
                Check(!File.ReadAllText(Path.Combine(directory,"settings.xml")).Contains(code),"Pairing code was written to settings");

                using(var pending=new CancellationTokenSource()) {
                    typeof(MainWindow).GetField("connectionWork",Private).SetValue(host,pending);
                    ClickForget(host);
                    Check(pending.IsCancellationRequested&&host.AutomaticConnection==null,"Forgetting left a saved auto-connect or an in-flight attempt");
                }
                var forgotten=Preferences.Load(directory);
                Check(forgotten.AutoConnectLast&&forgotten.WirelessAddress==""&&forgotten.WirelessIdentity==""&&forgotten.WirelessPairingGuid=="",
                    "The forget menu did not clear only the remembered wireless device");
                page.Wireless.PerformClick();
                Check(page.PairingActive&&!page.Pairing.AddressInput.Visible&&page.Pairing.CodeInput.Text=="","Forgetting did not restore first use");
                page.Pairing.Back.PerformClick();
                Check(page.Wired.Visible&&page.Wireless.Visible&&page.AutoConnect.Checked,"Back did not restore the two transport cards");
                page.Wireless.PerformClick();page.Pairing.Cable.PerformClick();
                await WaitFor(()=>Preferences.Load(directory).WirelessAddress==legacy);
                Check(requests.Contains("-d get-serialno"),"The cable button did not reach legacy wireless setup");
                using(var reopened=new MainWindow(directory,service))
                    Check(reopened.AutomaticConnection==ConnectionMode.Wireless,"Previously saved cable-based wireless could not restart automatically");
                }catch(Exception error){problem=error;}finally{host.Close();}
                }));
                Application.Run(host);
                if(problem!=null)throw new Exception(problem.ToString(),problem);
            }
        } finally {
            if(Directory.Exists(directory)){foreach(string file in Directory.GetFiles(directory))File.Delete(file);Directory.Delete(directory);}
        }
        Console.WriteLine("PASS: first Wireless click, code validation, manual fallback, forget menu, cancellation, fresh setup and working cable command route.");
    }

    static void ClickForget(MainWindow host) {
        typeof(MainWindow).GetMethod("BuildMenu",Private).Invoke(host,null);
        var menu=(ContextMenuStrip)typeof(MainWindow).GetField("menu",Private).GetValue(host);
        foreach(ToolStripItem item in menu.Items)if(item.Text=="更多设置") {
            foreach(ToolStripItem command in ((ToolStripMenuItem)item).DropDownItems)if(command.Text=="忘记无线设备") {
                Check(command.Enabled,"The remember/forget entry is disabled");command.PerformClick();return;
            }
        }
        throw new Exception("More Settings did not include the forget action");
    }
    static async Task WaitFor(Func<bool> condition) {
        var clock=Stopwatch.StartNew();
        while(!condition()) {
            if(clock.ElapsedMilliseconds>=3500)throw new Exception("Inline wireless result did not reach the window");
            await Task.Delay(10);
        }
    }
    static void Check(bool valid,string message){if(!valid)throw new Exception(message);}
}
