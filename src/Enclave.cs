using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Security.Cryptography;

[Serializable] public class Preferences {
    public int X = -1, Y = -1, Width = 440, Height = 820;
    public int Quality = 1;
    public int FrameRate = 120; // Compatibility only; capture has no frontend frame-rate cap.
    public bool ShowFps = false;
    public bool Audio = true, Pinned = false, HideNavigation = false, DarkMode = false;
    public int Connection = (int)ConnectionMode.Usb;
    public int Platform = (int)PhonePlatform.Android;
    public int IosConnection = (int)ConnectionMode.Usb;
    public bool AutoConnectLast;
    public bool SyncClipboard;
    public string WirelessAddress = "", WirelessIdentity = "";
    public string WirelessPairingGuid = "";
    public int CornerWidth,CornerHeight;
    public int[] CornerRadii=new int[0];
    public double Aspect = 0.45;
    public static string DefaultDirectory {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Program.ProfileName);}}
    public static Preferences Load(string directory) {
        try {using(var file=File.OpenRead(Path.Combine(directory,"settings.xml"))) {
            var preferences=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(file);
            preferences.Quality=Math.Max(0,Math.Min(2,preferences.Quality));preferences.FrameRate=120;
            if(preferences.Connection!=1 && preferences.Connection!=2)preferences.Connection=1;
            if(preferences.IosConnection!=1 && preferences.IosConnection!=2)preferences.IosConnection=1;
            if(preferences.Platform!=(int)PhonePlatform.Ios)preferences.Platform=(int)PhonePlatform.Android;
            return preferences;
        }} catch{return new Preferences();}
    }
}

static class Native {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr child);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int n, int value);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int height, bool repaint);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr SetFocus(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc callback, IntPtr data);
    public delegate bool EnumProc(IntPtr h, IntPtr data);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    public const string SurfaceTitle="FeiDiKuai.Surface";
    public static IntPtr FindReadyMirrorWindow(int processId) {
        IntPtr found=IntPtr.Zero;
        EnumWindows((window,data)=>{
            uint pid;GetWindowThreadProcessId(window,out pid);
            if(pid!=(uint)processId || !IsWindowVisible(window))return true;
            var name=new StringBuilder(128);GetClassName(window,name,name.Capacity);
            if(!name.ToString().StartsWith("SDL",StringComparison.Ordinal))return true;
            var title=new StringBuilder(128);GetWindowText(window,title,title.Capacity);
            if(title.ToString()!=SurfaceTitle)return true;
            found=window;return false;
        },IntPtr.Zero);
        return found;
    }
}

static class Program {
#if ENCLAVE_PUBLIC
    internal const string ProfileName="FeiDiKuai.Public", Caption="飞地 Enclave · " + Theme.Version + " 预览版";
#elif ENCLAVE_PREVIEW
    internal const string ProfileName="FeiDiKuai.PhotoPreview.0160", Caption="飞地 Enclave · " + Theme.Version + " 预览版";
#else
    internal const string ProfileName="FeiDiKuai", Caption="飞地 Enclave";
#endif
    public static EventWaitHandle ActivateEvent;
    [STAThread] static void Main() {
        bool first;
        using (var mutex = new Mutex(true, "Local\\"+ProfileName+".Desktop.v1", out first)) {
            ActivateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\"+ProfileName+".Activate.v1");
            if (!first) { ActivateEvent.Set(); return; }
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var window=new MainWindow();
            Application.Run(window);
            window.FinishRuntime();
            ActivateEvent.Dispose();
        }
    }
}

partial class MainWindow : Form {
    PhoneCorners phoneCorners;
    EdgeChrome edgeChrome;
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly string data;
    readonly MirrorInputPanel video = new MirrorInputPanel();
    readonly Label status = new Label();
    readonly Label fpsBadge=new Label {AutoSize=false,TextAlign=ContentAlignment.MiddleCenter,AccessibleName="投屏实际显示帧率",Visible=false};
    int renderedFps=-1;
    long fpsUpdatedTicks;
    readonly SleepOverlay sleep = new SleepOverlay();
    readonly ConnectionHome connectionHome;
    IosSession iosSession;
    IosWorkspace iosWorkspace;
    bool appleSupportRunning;
    bool awaitingChoice=true;
    readonly TableLayoutPanel nav = new TableLayoutPanel();
    readonly Button back = new NavigationButton {Symbol=0}, home = new NavigationButton {Symbol=1}, recent = new NavigationButton {Symbol=2};
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Stopwatch startup = new Stopwatch();
    readonly object logLock = new object();
    readonly StringBuilder log = new StringBuilder();
    readonly string previousLog;
    readonly SessionLogStore checkpoints;
    int logDirty;
    long lastLogFlushTicks;
    string lastFailure="",lastCoreError="";
    bool exportBusy;
    Process mirror;
    int outputReaders;
    DateTime outputDeadline;
    IntPtr child;
    IntPtr placedChild;
    Size placedVideoSize,clippedVideoSize;
    PhoneCorners clippedCorners;
    Preferences prefs;
    bool closing, stopping, connected;
    DateTime retryAt = DateTime.MaxValue;
    string core;
    int failures;
    ContextMenuStrip menu;
    Panel titleBar;
    readonly ToolTip tips = new ToolTip();
    double pendingAspect;
    bool layoutReady;
    bool stateQueryBusy, statePollingMinimized, waking, asleep;
    DeviceStateSession stateSession;
    CancellationTokenSource androidRequests;
    int sessionGeneration;
    DateTime nextStateQuery=DateTime.MinValue,wakeDeadline;
    DeviceTarget activeTarget=DeviceTarget.Usb;
    UsbSessionBinding usbSessionBinding;
    bool SessionTargetBound {get;set;}
    CancellationTokenSource connectionWork;
    readonly WirelessConnection wireless;
    int connectionGeneration;
    bool unauthorized,multipleDevices;

    public MainWindow(string preferencesDirectory=null):this(preferencesDirectory,null){}
    internal MainWindow(string preferencesDirectory,WirelessConnection wireless) {
        data=preferencesDirectory??Preferences.DefaultDirectory;
        Directory.CreateDirectory(data);
        previousLog=ReadPreviousLog(Path.Combine(data,"last-session.log"));
        checkpoints=new SessionLogStore(Path.Combine(data,"last-session.log"));
        prefs=Preferences.Load(data);Theme.Dark=prefs.DarkMode;
        Append("SESSION_START DATE="+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")+" VERSION="+Theme.Version+" CORE=5.0.1");
        phoneCorners=PhoneCorners.FromCache(prefs.CornerWidth,prefs.CornerHeight,prefs.CornerRadii);
        connectionHome=new ConnectionHome(prefs);
        core = Path.Combine(root, "scrcpy-win64-v5.0.1");
        this.wireless=wireless??new WirelessConnection(Path.Combine(core,"adb.exe"),Append);
        Text = Program.Caption;
        FormBorderStyle = FormBorderStyle.None;DoubleBuffered=true;ResizeRedraw=true;
        Padding = new Padding(0);
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        MinimumSize = new Size(UiMetrics.Px(192),UiMetrics.Px(240));
        Size = new Size(Math.Max(320,prefs.Width), Math.Max(420,prefs.Height));
        StartPosition = FormStartPosition.CenterScreen;
        if (prefs.X >= 0 && Array.Exists(Screen.AllScreens, s => s.WorkingArea.IntersectsWith(new Rectangle(prefs.X,prefs.Y,Width,Height)))) {
            StartPosition = FormStartPosition.Manual; Location = new Point(prefs.X,prefs.Y);
        }
        Size = new Size(Math.Min(Width,Screen.FromControl(this).WorkingArea.Width),Math.Min(Height,Screen.FromControl(this).WorkingArea.Height));
        TopMost = prefs.Pinned;
        string icon = Path.Combine(root,"飞地Enclave.ico");
        if (File.Exists(icon)) Icon = new Icon(icon);
        var top = new ChromePanel { Dock=DockStyle.Top, Height=EdgeChrome.TopExtent, BackColor=BackColor };
        titleBar=top;
        var brand = new Label { Text="飞地 Enclave", TextAlign=ContentAlignment.MiddleLeft, ForeColor=Theme.Text, Font=Theme.Title, UseCompatibleTextRendering=true };
        MouseEventHandler drag=(s,e)=> { if(e.Button==MouseButtons.Left || e.Button==MouseButtons.Right) { Native.ReleaseCapture(); Point p=((Control)s).PointToScreen(e.Location);Native.SendMessage(Handle,0xA1,new IntPtr(2),new IntPtr((p.Y<<16)|(p.X&65535))); } };
        top.MouseDown+=drag; brand.MouseDown+=drag;
        MouseDown+=drag;
        connectionHome.MouseDown+=drag;
        var more = MakeButton("more", "设置与窗口选项"); more.Dock=DockStyle.Right; more.Width=34;
        more.Click += (s,e) => { BuildMenu(); menu.Show(more,new Point(more.Width,more.Height+UiMetrics.Px(8)),ToolStripDropDownDirection.BelowLeft); };
        var pin = MakeButton("pin", "切换窗口置顶"); pin.Dock=DockStyle.Right; pin.Width=32;
        pin.Toggled=TopMost;
        pin.Click += (s,e) => { TopMost=!TopMost; prefs.Pinned=TopMost; pin.Toggled=TopMost;pin.Invalidate(); SavePreferences(); BeginInvoke(new Action(FocusPhoneInput)); };
        var minimize=MakeButton("minimize","最小化"); minimize.Dock=DockStyle.Right;minimize.Width=32;minimize.Click+=(s,e)=>WindowState=FormWindowState.Minimized;
        var close=MakeButton("close","关闭");close.Dock=DockStyle.Right;close.Width=34;close.FlatAppearance.MouseOverBackColor=Color.FromArgb(180,55,65);close.Click+=(s,e)=>Close();
        top.Controls.Add(brand); top.Controls.Add(pin); top.Controls.Add(more); top.Controls.Add(minimize); top.Controls.Add(close);
        var tools=new[]{pin,more,minimize,close};
        Action arrange=()=>{
            int inset=UiMetrics.Px(8),width=Math.Min(UiMetrics.Px(40),Math.Max(24,(top.Width-inset*2)/4));
            int left=top.Width-inset-width*4;
            for(int i=0;i<tools.Length;i++){tools[i].Dock=DockStyle.None;tools[i].SetBounds(left+width*i,UiMetrics.Px(2),width,Math.Max(1,top.Height-UiMetrics.Px(4)));}
            int available=Math.Max(0,left-UiMetrics.Px(24));
            brand.SetBounds(UiMetrics.Px(16),0,available,top.Height);
            brand.Text=available>=UiMetrics.Px(112)?"飞地 Enclave":available>=UiMetrics.Px(40)?"飞地":"";
            brand.Visible=brand.Text.Length>0;
        };
        top.Resize+=(s,e)=>arrange();arrange();
        nav.Dock=DockStyle.Fill; nav.Height=EdgeChrome.BottomExtent;nav.Visible=true; nav.ColumnCount=3; nav.RowCount=1;nav.Padding=new Padding(UiMetrics.Px(8),UiMetrics.Px(6),UiMetrics.Px(8),UiMetrics.Px(6));
        nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.333F)); nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.333F)); nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.334F));
        SetupButton(back,"","返回"); SetupButton(home,"","主页"); SetupButton(recent,"","最近任务");
        nav.Controls.Add(back,0,0); nav.Controls.Add(home,1,0); nav.Controls.Add(recent,2,0);
        back.Click+=(s,e)=>Navigate(0); home.Click+=(s,e)=>Navigate(1); recent.Click+=(s,e)=>Navigate(2);
        status.Text="正在连接手机…"; status.Dock=DockStyle.Fill; status.TextAlign=ContentAlignment.MiddleCenter;
        status.Padding=new Padding(20); status.ForeColor=Color.FromArgb(172,181,198);
        video.Dock=DockStyle.Fill; video.BackColor=Color.FromArgb(16,18,22); video.Controls.Add(status);
        video.Controls.Add(sleep);sleep.WakeRequested+=(s,e)=>WakePhone();
        video.Controls.Add(connectionHome);connectionHome.BringToFront();status.Visible=false;
        connectionHome.ConnectionChosen+=(s,e)=>SelectConnection(connectionHome.SelectedMode.Value);
        connectionHome.SelectionCancelled+=(s,e)=>ReturnToHome();
        connectionHome.AutoConnectChanged+=(s,e)=>{prefs.AutoConnectLast=connectionHome.AutoConnect.Checked;SavePreferences();};
        connectionHome.DiagnosticsRequested+=async (s,e)=>await ExportDiagnostics();
        connectionHome.PairingCreated+=page=>{
            page.PairRequested+=(s,e)=>{
                string address=page.Endpoint,code=page.PairingCode;
                BeginWirelessSetup((service,token)=>service.PairAndConnect(address,code,token));
            };
            page.Cable.Click+=(s,e)=>BeginWirelessSetup((service,token)=>service.SetupOrConnect("","",token));
            page.Guide.LinkClicked+=(s,e)=>ShowConnectionGuide(PhonePlatform.Android,ConnectionMode.Wireless);
        };
        video.Resize+=(s,e)=>FitVideo();
        Controls.Add(video);fpsBadge.Font=AppFonts.Create(8F);fpsBadge.Region=PhoneCorners.RegionFor(new Size(74,22),null);Controls.Add(fpsBadge);fpsBadge.BringToFront();
        InitializeInteractions();
        Deactivate+=(s,e)=>{if(iosSession!=null)iosWorkspace.Surface.Release();};
        layoutReady=true; ApplyAspect();
        Resize+=(s,e)=>FitVideo();
        timer.Interval=40; timer.Tick+=Tick;
        Shown+=(s,e)=> {
            edgeChrome=new EdgeChrome(this,top,nav,()=>menu!=null && menu.Visible,ShowNavigationBar);
            ListenForActivation();
            FlushLog();
            var initial=AutomaticConnection;
            if(initial.HasValue)BeginInvoke(new Action(()=>{if(!closing && awaitingChoice && prefs.AutoConnectLast)BeginConnection((PhonePlatform)prefs.Platform,initial.Value,true);}));
        };
        FormClosing+=OnClosing;
        SetNavigation(false);ApplyPalette();
    }
    ChromeButton MakeButton(string symbol,string accessible) { var b=new ChromeButton {Symbol=symbol};SetupButton(b,"",accessible);return b; }
    void SetupButton(Button b,string text,string accessible) {
        b.Text=text; b.AccessibleName=accessible; b.Dock=DockStyle.Fill; b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderSize=0; b.FlatAppearance.MouseOverBackColor=Color.FromArgb(43,49,58);
        b.FlatAppearance.MouseDownBackColor=Color.FromArgb(55,68,80);
        b.BackColor=BackColor; b.ForeColor=ForeColor; b.Margin=new Padding(0); b.Cursor=Cursors.Hand;
        tips.SetToolTip(b,accessible);
    }
    void SetNavigation(bool enabled) { back.Enabled=home.Enabled=recent.Enabled=enabled; }
    bool ShowNavigationBar() {
        if(awaitingChoice||prefs.HideNavigation)return false;
        return connectionHome.Platform==PhonePlatform.Ios?iosWorkspace!=null&&iosWorkspace.Controlled:connectionHome.Platform==PhonePlatform.Android;
    }
    void UpdateIosNavigation() {
        SetNavigation(iosWorkspace.Controlled);
        back.Enabled=iosWorkspace.CanGoBack;
        tips.SetToolTip(back,"从 iPhone 左边缘向右滑。适用于支持此手势的页面。");
    }
    async void PrepareAppleSupport() {
        if(iosSession==null||closing)return;
        if(appleSupportRunning){iosWorkspace.FinishAppleSupport(20);return;}
        var requested=iosSession;appleSupportRunning=true;int result=20;
        try {
            string helper=Path.Combine(root,"components","ios","Enclave.AppleSupportSetup.exe");
            if(File.Exists(helper)) {
                result=await Task.Run(()=>{
                    using(var process=Process.Start(new ProcessStartInfo(helper,"--install-devices") {
                        WorkingDirectory=Path.GetDirectoryName(helper),UseShellExecute=false,CreateNoWindow=true
                    })) {
                        process.WaitForExit();
                        return process.ExitCode;
                    }
                });
            }
        } catch(Exception error) {
            Append("IOS_APPLE_SUPPORT_FAILED TYPE="+error.GetType().Name);
        } finally {appleSupportRunning=false;}
        Append("IOS_APPLE_SUPPORT RESULT="+result);
        if(!closing&&iosSession==requested&&!requested.Stopping)iosWorkspace.FinishAppleSupport(result);
    }
    void StartMirror() {
        if(awaitingChoice || closing || mirror!=null || iosSession!=null || connectionWork!=null || !retiring.IsCompleted || connectionHome.Platform!=PhonePlatform.Android)return;
        if(prefs.Connection==(int)ConnectionMode.Wireless)ConnectWireless(false);
        else LaunchMirror(DeviceTarget.Usb);
    }
    void SelectConnection(ConnectionMode mode) {
        if(connectionHome.Platform.HasValue)BeginConnection(connectionHome.Platform.Value,mode,false);
    }
    bool HasSavedWireless {get{return WirelessConnection.HasSaved(prefs.WirelessAddress,prefs.WirelessIdentity,prefs.WirelessPairingGuid);}}
    internal ConnectionMode? AutomaticConnection {
        get {
            if(!prefs.AutoConnectLast)return null;
            if(prefs.Platform==(int)PhonePlatform.Ios)return (ConnectionMode)prefs.IosConnection;
            return prefs.Connection==(int)ConnectionMode.Wireless&&!HasSavedWireless?null:(ConnectionMode?)prefs.Connection;
        }
    }
    void TickIos() {
        if(activity.Visible&&DateTime.UtcNow>=activityUntil){activity.Visible=false;activityPriority=0;}
        string message;while(iosSession.TryRead(out message)) {
            if(iosSession.Stopping)continue;
            iosWorkspace.Accept(message);
            if(iosWorkspace.Streaming&&iosWorkspace.Controlled&&iosConnectTick!=0){
                long elapsed=(System.Diagnostics.Stopwatch.GetTimestamp()-iosConnectTick)*1000/System.Diagnostics.Stopwatch.Frequency;
                if(!iosFirstFrame){iosFirstFrame=true;Append("IOS_INTERACTIVE_MS="+elapsed);}
                if(message.StartsWith("MIRROR_STREAM ")&&!iosWorkspace.Direct)Append("IOS_CONNECTED_MS="+elapsed);
            }
            if(message.StartsWith("READY "))Append("IOS_ENGINE=ready");
            else if(message=="CONNECTING")Append("IOS_CAPTURE=starting");
            else if(message.StartsWith("STREAM "))Append("IOS_CAPTURE=streaming");
            else if(message.StartsWith("DIRECT_OFFER "))Append("IOS_DIRECT="+(message=="DIRECT_OFFER saved"?"saved":"setup"));
            else if(message.StartsWith("DIRECT_PREPARED "))Append("IOS_DIRECT=usb_confirmed");
            else if(Regex.IsMatch(message,@"^DIRECT_(FIRST_MS [0-9]{1,10}|SAMPLE [0-9]{1,6} [0-9]{1,10})$"))Append("IOS_"+message);
            else if(message.StartsWith("DIRECT_STREAM ")&&iosWorkspace.Direct&&iosWorkspace.Streaming)Append("IOS_DIRECT=frame_and_control");
            else if(message=="AIRPLAY_ACTIVE")Append("IOS_CAPTURE=airplay");
            else if(Regex.IsMatch(message,@"^AUTO_STAGE (swipe|mirror|receiver|incoming|cancelled|interrupted|manual|ocr|list|controls|unavailable|wake_requested|wake_unavailable|unlocked)$"))Append("IOS_"+message);
            else if(Regex.IsMatch(message,@"^MIRROR_READY_MS [0-9]{1,10}$"))Append("IOS_"+message);
            else if(message.StartsWith("MIRROR_STREAM "))Append("IOS_CAPTURE=airplay_upgrade");
            else if(message.StartsWith("USB_CAPTURE_STATUS "))Append("IOS_"+message);
            else if(Regex.IsMatch(message,@"\ATOUCH_REASON (usb|wireless) (trust|developer|image|driver|bridge|service|network|identity|timeout|locked|unknown)\z"))Append("IOS_"+message);
            else if(message.StartsWith("ERROR ")){lastFailure=iosWorkspace.LastError;Append("IOS_ERROR=reported");}
            else if(message.StartsWith("TOUCH_ERROR ")&&iosWorkspace.LastError.Length>0){lastFailure=iosWorkspace.LastError;Append("IOS_TOUCH_ERROR=reported");}
        }
        if(Interlocked.CompareExchange(ref logDirty,0,0)!=0&&DateTime.UtcNow.Ticks-Interlocked.Read(ref lastLogFlushTicks)>TimeSpan.FromSeconds(2).Ticks)FlushLog();
        if(iosSession.Exited) {
            bool stopped=iosSession.Stopping&&!iosSession.Faulted;string error=iosSession.Faulted?"输入通道暂时繁忙，连接已安全结束，请重试。":iosWorkspace.LastError;
            StopMirror();awaitingChoice=true;status.Visible=false;
            if(!stopped){connectionHome.ShowTransports(PhonePlatform.Ios);ShowConnectionFailure(error.Length>0?error:"iPhone 连接已结束，请重试。");}
            return;
        }
        if(iosSession.Stopping)return;
        if(iosSession.StartupFailed) {
            StopMirror();connectionHome.ShowTransports(PhonePlatform.Ios);
            ShowConnectionFailure("iPhone 引擎启动超时，请重试。");
        }
    }
    void ShowConnectionFailure(string message) {
        lastFailure=message;Append("CONNECTION_FAILURE "+message.Replace("\n"," / "));
        if(!connectionHome.Visible)return;
        awaitingChoice=true;retryAt=DateTime.MaxValue;status.Visible=false;connectionHome.ResetChoice(message);
        FlushLog();
    }
    void ConnectWireless(bool setup,bool startup=false) {
        string address=prefs.WirelessAddress,identity=prefs.WirelessIdentity,guid=prefs.WirelessPairingGuid;
        if(startup) {
            RunWirelessConnection((service,token)=>service.ConnectAtStartup(address,identity,token,guid));
            return;
        }
        RunWirelessConnection((service,token)=>setup?service.SetupOrConnect(address,identity,token,guid):service.ConnectSaved(address,identity,token,guid));
    }
    void BeginWirelessSetup(Func<WirelessConnection,CancellationToken,WirelessResult> connect) {
        if(closing||connectionWork!=null||iosSession!=null||mirror!=null||!connectionHome.PairingActive)return;
        awaitingChoice=false;lastFailure="";
        connectionHome.BeginConnecting(ConnectionMode.Wireless);
        RunWirelessConnection(connect,true);
    }
    async void RunWirelessConnection(Func<WirelessConnection,CancellationToken,WirelessResult> connect,bool fromSetup=false) {
        if(awaitingChoice || closing || mirror!=null || iosSession!=null || connectionWork!=null || !retiring.IsCompleted)return;
        int generation=++connectionGeneration;
        var cancellation=new CancellationTokenSource();connectionWork=cancellation;
        retryAt=DateTime.MaxValue;status.Visible=true;
        status.Text="正在无线连接…";
        WirelessResult result;
        try {
            var work=Task.Run(()=>connect(wireless,cancellation.Token));
            wirelessWork=work;
            result=await work;
        } catch(OperationCanceledException){return;}
        catch(Exception ex) {Append("WIRELESS_EXCEPTION TYPE="+ex.GetType().Name);result=WirelessResult.Failed("无线连接暂不可用。\n请检查 Wi-Fi 后重试。",true);}
        finally {if(ReferenceEquals(connectionWork,cancellation)){connectionWork=null;wirelessWork=null;}cancellation.Dispose();}
        if(closing || IsDisposed || generation!=connectionGeneration)return;
        if(!result.Success) {
            bool paired=WirelessConnection.HasSaved("",result.Identity,result.PairingGuid);
            if(paired) {
                prefs.Platform=(int)PhonePlatform.Android;prefs.Connection=(int)ConnectionMode.Wireless;
                prefs.WirelessAddress="";prefs.WirelessIdentity=result.Identity;prefs.WirelessPairingGuid=result.PairingGuid;SavePreferences();
            }
            status.Text=result.Error;
            if((fromSetup&&!paired)||result.Code=="identity_mismatch"||result.Code=="unauthorized"&&!fromSetup&&WirelessConnection.ValidPairingGuid(prefs.WirelessPairingGuid)) {
                lastFailure=result.Error;awaitingChoice=true;status.Visible=false;
                bool needAddress=result.Code=="pair_address_required";
                connectionHome.ShowPairing(result.Error,needAddress||result.Code=="pair_failed",needAddress);
            }else ShowConnectionFailure(result.Error);
            Append("WIRELESS_CONNECT=failed CODE="+result.Code);FlushLog();return;
        }
        prefs.Platform=(int)PhonePlatform.Android;prefs.Connection=(int)ConnectionMode.Wireless;
        prefs.WirelessAddress=result.Address;prefs.WirelessIdentity=result.Identity;prefs.WirelessPairingGuid=result.PairingGuid??"";SavePreferences();
        LaunchMirror(result.Target);
    }
    void ForgetWirelessDevice() {
        if(closing||iosSession!=null||connectionHome.Platform==PhonePlatform.Ios||!HasSavedWireless)return;
        prefs.WirelessAddress=prefs.WirelessIdentity=prefs.WirelessPairingGuid="";
        if(mirror==null||activeTarget.IsWireless) {
            awaitingChoice=true;StopMirror();lastFailure="";status.Visible=false;
            connectionHome.ShowTransports(PhonePlatform.Android);
        }
        SavePreferences();Append("WIRELESS_DEVICE=forgotten");
    }
    void LaunchMirror(DeviceTarget target) {
        if(awaitingChoice || closing || mirror!=null || iosSession!=null || !retiring.IsCompleted)return;
        activeTarget=target;unauthorized=multipleDevices=false;lastCoreError="";
        sessionGeneration++;ResetDeviceState();
        SessionTargetBound=target.Selector.StartsWith("-s ",StringComparison.Ordinal);
        var binding=SessionTargetBound?null:new UsbSessionBinding();usbSessionBinding=binding;
        retryAt=DateTime.MaxValue; connected=false; child=IntPtr.Zero;
        status.Visible=true; status.Text=target.IsWireless?"正在无线连接…":"正在连接手机…"; SetNavigation(false); startup.Restart();
        if (!File.Exists(Path.Combine(core,"scrcpy.exe"))) { status.Text="找不到投屏组件。\n请保留飞地 Enclave旁的 scrcpy-win64-v5.0.1 文件夹。";ShowConnectionFailure(status.Text); return; }
        // USB keeps the original direct startup path; only wireless needs connection preparation.
        string args=MirrorArguments.Build(target,prefs.Quality,prefs.Audio);
        try {
            var p=new Process(); p.StartInfo=new ProcessStartInfo(Path.Combine(core,"scrcpy.exe"),args) {
                WorkingDirectory=core, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8
            };
            p.StartInfo.EnvironmentVariables["ADB"]=Path.Combine(core,"adb.exe");
            p.StartInfo.EnvironmentVariables["SDL_MOUSE_AUTO_CAPTURE"]="0";
            DataReceivedEventHandler read=(s,e)=>{
                lock(outputGate) {
                    if(mirror!=p)return;
                    if(e.Data==null){Interlocked.Decrement(ref outputReaders);return;}
                    if(binding!=null)binding.Observe(e.Data);
                    Receive(e.Data);
                }
            };
            p.OutputDataReceived+=read;p.ErrorDataReceived+=read;
            lock(outputGate){mirror=p;outputReaders=2;outputDeadline=DateTime.MaxValue;}
            Append("START "+DateTime.Now.ToString("s")+" TRANSPORT="+(target.IsWireless?"wireless":"usb"));
            p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();timer.Start();
        } catch(Exception ex) { StopMirror();status.Text="启动失败："+ex.Message;ShowConnectionFailure(status.Text); }
    }
    void Receive(string line) {
        if(line==null) return;
        int fps=StreamPreset.ParseRenderedFps(line);
        if(fps>=0){int previous=Interlocked.Exchange(ref renderedFps,fps);Interlocked.Exchange(ref fpsUpdatedTicks,DateTime.UtcNow.Ticks);if(previous<0){Append("FPS_COUNTER=active FIRST="+fps);FlushLog();}return;}
        Append(line);
        var texture=Regex.Match(line,@"Texture(?:\s*\([^)]*\))?:\s*(\d+)x(\d+)");
        if(texture.Success) { double w,h; if(double.TryParse(texture.Groups[1].Value,out w) && double.TryParse(texture.Groups[2].Value,out h) && h>0) pendingAspect=w/h; }
        if(line.IndexOf("ERROR",StringComparison.OrdinalIgnoreCase)>=0) {
            lastCoreError=DiagnosticReport.Redact(line);
            unauthorized|=line.IndexOf("unauthorized",StringComparison.OrdinalIgnoreCase)>=0;
            multipleDevices|=line.IndexOf("more than one",StringComparison.OrdinalIgnoreCase)>=0 || line.IndexOf("multiple",StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
    void Append(string line) { lock(logLock) { log.Append(DateTimeOffset.Now.ToString("HH:mm:ss.fff zzz")+" ").AppendLine(line); if(log.Length>80000) {int cut=log.ToString().IndexOf('\n',20000);log.Remove(0,cut<0?20000:cut+1);}logDirty=1; } }
    void RefreshSessionTarget() {
        if(usbSessionBinding==null)return;
        DeviceTarget selected;
        bool bound=usbSessionBinding.TryGetTarget(out selected);
        if(bound)activeTarget=selected;
        SessionTargetBound=bound;
    }
    void Tick(object sender,EventArgs e) {
        if(closing || stopping) return;
        if(iosSession!=null){TickIos();return;}
        RefreshSessionTarget();
        if(Interlocked.CompareExchange(ref logDirty,0,0)!=0 && DateTime.UtcNow.Ticks-Interlocked.Read(ref lastLogFlushTicks)>TimeSpan.FromSeconds(2).Ticks)FlushLog();
        UpdateFpsBadge();
        InteractionTick();
        bool minimized=WindowState==FormWindowState.Minimized;
        if(minimized!=statePollingMinimized){statePollingMinimized=minimized;nextStateQuery=DateTime.MinValue;}
        if(connected && !stateQueryBusy && DateTime.UtcNow>=nextStateQuery)QueryDeviceState();
        double aspect=Interlocked.Exchange(ref pendingAspect,0);
        if(aspect>0) { prefs.Aspect=aspect;ApplyAspect(); }
        if(connected && child!=IntPtr.Zero && !asleep && !minimized)FitNativeVideo(video.ClientSize);
        if(mirror==null) { if(DateTime.Now>=retryAt)StartMirror();return; }
        if(mirror.HasExited) {
            // The exit signal can beat the last redirected error. Let both
            // readers deliver EOF without waiting on the UI thread.
            if(Volatile.Read(ref outputReaders)>0) {
                if(outputDeadline==DateTime.MaxValue)outputDeadline=DateTime.UtcNow.AddMilliseconds(300);
                if(DateTime.UtcNow<outputDeadline)return;
            }
            int code=mirror.ExitCode;Append("MIRROR_EXIT CODE="+code+" WAS_READY="+connected+" TRANSPORT="+(activeTarget.IsWireless?"wireless":"usb"));
            bool wasConnected=connected;StopMirror();
            if(code==0 && wasConnected) {Close();return;}
            status.Text=unauthorized?"请在手机上允许调试。\n授权后会自动连接。":activeTarget.IsWireless?"无线连接已断开，正在重试…\n请确认同一 Wi-Fi 和手机的无线调试。":"未连接到手机\n请插上数据线，或在连接方式中选择无线。";
            if(multipleDevices) {status.Text="检测到多台 USB 设备。\n请只连接一台需要控制的手机。";retryAt=DateTime.MaxValue;}
            else {failures++;retryAt=DateTime.Now.AddSeconds(Math.Min(10,2+failures));}
            if(!wasConnected && !unauthorized && !multipleDevices)status.Text=activeTarget.IsWireless?"无线投屏未能启动。\n请导出诊断，保留具体错误。":"投屏未能启动。\n请检查调试授权，或导出诊断。";
            ShowConnectionFailure(status.Text);
            if(retryAt!=DateTime.MaxValue)timer.Start();
            FlushLog(); return;
        }
        if(child==IntPtr.Zero) {
            // scrcpy positions/shows this window on its first frame. Attaching it while
            // hidden races that one-time move and can send the embedded child offscreen.
            IntPtr found=Native.FindReadyMirrorWindow(mirror.Id);
            if(found!=IntPtr.Zero) {
                Native.ShowWindow(found,0);
                int style=Native.GetWindowLong(found,-16);
                Native.SetWindowLong(found,-16,(style & ~unchecked((int)0x80000000) & ~0x00CF0000) | 0x40000000);
                Native.SetParent(found,video.Handle);
                if(Native.GetParent(found)!=video.Handle) { Append("Window embedding failed"); StopMirror(); status.Text="窗口整合失败，请在设置中查看日志。";ShowConnectionFailure(status.Text); return; }
                child=found; FitVideo(); Native.ShowWindow(child,5); status.Visible=false;connectionHome.Finish();
                connected=true; failures=0;androidRequests=new CancellationTokenSource();
                SetNavigation(true);BeginInteractionSession();ReadPhoneCorners();
                Append("SURFACE_READY_MS="+startup.ElapsedMilliseconds+" TRANSPORT="+(activeTarget.IsWireless?"wireless":"usb")); FlushLog();
            } else if(startup.Elapsed.TotalSeconds>20) { Append("Connection timeout"); StopMirror(); status.Text="连接超时，请检查手机后重试。"; retryAt=DateTime.Now.AddSeconds(3);ShowConnectionFailure(status.Text);if(retryAt!=DateTime.MaxValue)timer.Start(); }
        }
    }
    void FitVideo() {
        if(edgeChrome!=null){edgeChrome.Layout();return;}
        var previous=Region;Region=PhoneCorners.RegionFor(ClientSize,phoneCorners);if(previous!=null)previous.Dispose();
        FitNativeVideo(video.ClientSize);
    }
    internal void LayoutPhone(Rectangle rect) {
        video.Dock=DockStyle.None;video.Bounds=rect;
        LayoutInteractions(rect);
        double radius=10;
        if(phoneCorners!=null && Math.Abs((double)rect.Width/rect.Height-(double)phoneCorners.Width/phoneCorners.Height)<0.03)
            radius=phoneCorners.Radii[0]*Math.Min((double)rect.Width/phoneCorners.Width,(double)rect.Height/phoneCorners.Height);
        int inset=Math.Max(12,(int)Math.Ceiling(radius*0.35)+10);
        int badgeTop=Math.Max(inset+22,(int)Math.Ceiling(rect.Height*0.075));
        fpsBadge.SetBounds(rect.Left+inset,rect.Top+badgeTop,74,22);fpsBadge.BringToFront();
        if(clippedVideoSize!=rect.Size || clippedCorners!=phoneCorners) {
            var old=video.Region;video.Region=PhoneCorners.RegionFor(rect.Size,phoneCorners);if(old!=null)old.Dispose();
            clippedVideoSize=rect.Size;clippedCorners=phoneCorners;
        }
        FitNativeVideo(rect.Size);
    }
    void FitNativeVideo(Size size) {
        // Reveal keeps the parent and SDL child fixed; only a real size change needs a resize.
        if(child==IntPtr.Zero)return;
        if(child==placedChild && size==placedVideoSize) {
            Native.Rect actual;Rectangle expected=video.RectangleToScreen(new Rectangle(Point.Empty,size));
            if(Native.GetWindowRect(child,out actual) && actual.Left==expected.Left && actual.Top==expected.Top && actual.Right==expected.Right && actual.Bottom==expected.Bottom)return;
        }
        Native.MoveWindow(child,0,0,Math.Max(1,size.Width),Math.Max(1,size.Height),true);
        placedChild=child;placedVideoSize=size;
    }
    internal Region PhoneRegion(Size size){return PhoneCorners.RegionFor(size,phoneCorners);}
    internal Region OuterRegion(Rectangle visible,Size phone,double progress) {
        Size size=visible.Size;
        var profile=new PhoneCorners {Width=size.Width,Height=size.Height};
        double eased=progress*progress*(3-2*progress);
        bool match=phoneCorners!=null && Math.Abs((double)phone.Width/phone.Height-(double)phoneCorners.Width/phoneCorners.Height)<0.03;
        double scale=match?Math.Min((double)phone.Width/phoneCorners.Width,(double)phone.Height/phoneCorners.Height):0;
        for(int i=0;i<4;i++)profile.Radii[i]=(int)Math.Round((match?phoneCorners.Radii[i]*scale:10)*(1-eased)+10*eased);
        var region=PhoneCorners.RegionFor(size,profile);region.Translate(visible.Left,visible.Top);return region;
    }
    internal void RecordResize(int direction,Size initial){Append("OUTER_RESIZE="+direction+" FROM="+initial+" TO="+Size);FlushLog();}
    void UpdateFpsBadge(){
        fpsBadge.Visible=prefs.ShowFps && connected && !asleep;
        if(!fpsBadge.Visible)return;
        int fps=Interlocked.CompareExchange(ref renderedFps,0,0);
        bool fresh=DateTime.UtcNow.Ticks-Interlocked.Read(ref fpsUpdatedTicks)<TimeSpan.FromSeconds(3).Ticks;
        string text=(fresh&&fps>=0?fps.ToString():"—")+" FPS";
        if(fpsBadge.Text!=text)fpsBadge.Text=text;
    }
    async void ReadPhoneCorners() {
        int generation=sessionGeneration;
        var target=activeTarget;
        var token=androidRequests.Token;
        var request=Task.Run(()=>DeviceCommands.ReadCorners(Path.Combine(core,"adb.exe"),target,token));
        TrackExit(request);
        var corners=await request;
        if(closing || IsDisposed || generation!=sessionGeneration)return;
        phoneCorners=corners;
        if(corners!=null){prefs.CornerWidth=corners.Width;prefs.CornerHeight=corners.Height;prefs.CornerRadii=(int[])corners.Radii.Clone();SavePreferences();}
        if(edgeChrome!=null)edgeChrome.UpdateShape();else FitVideo();Append("PHONE_CORNERS="+(corners==null?"fallback":"device"));FlushLog();

    }
    void ResetDeviceState() {
        if(androidRequests!=null){androidRequests.Cancel();androidRequests.Dispose();androidRequests=null;}
        SessionTargetBound=false;usbSessionBinding=null;
        StopInteractionSession();
        if(stateSession!=null){stateSession.Dispose();stateSession=null;}
        Interlocked.Exchange(ref renderedFps,-1);Interlocked.Exchange(ref fpsUpdatedTicks,0);fpsBadge.Visible=false;
        asleep=false;waking=false;sleep.Visible=false;nextStateQuery=DateTime.MinValue;placedChild=IntPtr.Zero;
    }
    async void QueryDeviceState() {
        stateQueryBusy=true;int generation=sessionGeneration;
        nextStateQuery=DateTime.UtcNow.AddMilliseconds(WindowState==FormWindowState.Minimized?5000:250);
        var session=stateSession??(stateSession=new DeviceStateSession(Path.Combine(core,"adb.exe"),activeTarget));
        var queryTime=Stopwatch.StartNew();
        try {
            var result=await Task.Run(()=>session.ReadState());
            if(closing || IsDisposed || generation!=sessionGeneration || !connected)return;
            bool show=result.Display==DisplayState.Asleep;
            if(result.Display==DisplayState.Awake)waking=false;
            if(waking && DateTime.UtcNow>wakeDeadline){waking=false;Append("WAKE_CONFIRMATION=timeout");FlushLog();}
            if(show!=asleep) {
                asleep=show;
                if(child!=IntPtr.Zero)Native.ShowWindow(child,show?0:5);
                sleep.Visible=show;
                computerInput.Enabled=!show&&connected;
                if(show){ResetKeyboardScope(true);computerInput.CancelComposition();}else FocusPhoneInput();
                if(show)sleep.BringToFront();
                Append("DEVICE_DISPLAY="+result.Display+" STATE_QUERY_MS="+queryTime.ElapsedMilliseconds);FlushLog();
            }
            if(show)sleep.SetWaking(waking);
        } finally {stateQueryBusy=false;}
    }
    async void WakePhone() {
        if(waking || !connected || closing || androidRequests==null)return;
        waking=true;wakeDeadline=DateTime.UtcNow.AddSeconds(8);
        int generation=++sessionGeneration; // discard queries started before this user action
        sleep.SetWaking(true);
        var target=activeTarget;
        var token=androidRequests.Token;
        var request=Task.Run(()=>DeviceCommands.Wake(Path.Combine(core,"adb.exe"),target,token));
        TrackExit(request);
        bool success=await request;
        if(closing || IsDisposed || generation!=sessionGeneration)return;
        if(!success){waking=false;sleep.SetWaking(false);}
        nextStateQuery=DateTime.MinValue;
        Append("WAKE_REQUEST="+(success?"sent":"failed"));FlushLog();
    }
    void ToggleNavigation() {
        prefs.HideNavigation=!prefs.HideNavigation;SavePreferences();
    }
    void ApplyAspect() {
        if(!layoutReady || WindowState!=FormWindowState.Normal) return;
        double ratio= Math.Max(0.2,Math.Min(5,prefs.Aspect));
        var area=Screen.FromControl(this).WorkingArea;
        int chrome=Padding.Vertical+(edgeChrome==null?0:edgeChrome.ReservedHeight);
        int height=Math.Min(Math.Max(200,Height-chrome),Math.Max(1,area.Height-chrome-UiMetrics.Px(48)));
        int width=(int)Math.Round(height*ratio);
        if(width>area.Width) {width=area.Width;height=(int)Math.Round(width/ratio);}
        if(width<240) {width=240;height=(int)Math.Round(width/ratio);}
        Size=new Size(width+Padding.Horizontal,height+chrome);
        FitVideo();
    }
    void FitToCurrentScreen() {
        WindowState=FormWindowState.Normal;
        int top=edgeChrome==null?0:EdgeChrome.TopExtent,bottom=edgeChrome==null?0:EdgeChrome.BottomExtent;
        Rectangle fit=ScreenFit.Calculate(Screen.FromControl(this).WorkingArea,prefs.Aspect,top,bottom,UiMetrics.Scale);
        if(fit.IsEmpty)return;
        MinimumSize=new Size(Math.Min(UiMetrics.Px(192),fit.Width),Math.Min(UiMetrics.Px(240),fit.Height));Bounds=fit;FitVideo();SavePreferences();
    }
    internal void ResizeFromEdge(int hit,Rectangle bounds) {
        int[] hits={10,11,12,13,14,15,16,17};int direction=Array.IndexOf(hits,hit)+1;
        var r=new Native.Rect {Left=bounds.Left,Top=bounds.Top,Right=bounds.Right,Bottom=bounds.Bottom};
        IntPtr ptr=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Native.Rect)));
        try {Marshal.StructureToPtr(r,ptr,false);var message=Message.Create(Handle,0x214,new IntPtr(direction),ptr);WndProc(ref message);r=(Native.Rect)Marshal.PtrToStructure(ptr,typeof(Native.Rect));}
        finally {Marshal.FreeHGlobal(ptr);}
        Bounds=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x83) {m.Result=IntPtr.Zero;return;}
        const int WM_SIZING=0x214;
        if(m.Msg==WM_SIZING && layoutReady) {
            var r=(Native.Rect)Marshal.PtrToStructure(m.LParam,typeof(Native.Rect));
            int edge=m.WParam.ToInt32(),chrome=Padding.Vertical+(edgeChrome==null?0:edgeChrome.ReservedHeight);
            int frame=Padding.Horizontal;
            double ratio=Math.Max(0.2,Math.Min(5,prefs.Aspect));
            if(edge==3 || edge==6) {
                int width=Math.Max(MinimumSize.Width-frame,(int)Math.Round((r.Bottom-r.Top-chrome)*ratio)); r.Right=r.Left+width+frame;
                if(edge==3)r.Top=r.Bottom-(int)Math.Round(width/ratio)-chrome;else r.Bottom=r.Top+(int)Math.Round(width/ratio)+chrome;
            } else {
                int width=Math.Max(MinimumSize.Width,r.Right-r.Left),height=(int)Math.Round((width-frame)/ratio)+chrome;
                if(edge==4 || edge==7 || edge==1)r.Left=r.Right-width;else r.Right=r.Left+width;
                if(edge==4 || edge==5)r.Top=r.Bottom-height;else r.Bottom=r.Top+height;
            }
            Marshal.StructureToPtr(r,m.LParam,false);m.Result=new IntPtr(1);return;
        }
        base.WndProc(ref m);
    }
    async void Navigate(int action) {
        if(action<0||action>2)return;
        if(connectionHome.Platform==PhonePlatform.Ios) {
            if(iosSession==null||iosSession.Stopping||!iosWorkspace.Controlled||(action==0&&!iosWorkspace.CanGoBack))return;
            iosWorkspace.Surface.Release();
            iosSession.Send(action==0?"BACK":action==1?"HOME":"RECENT");
            iosWorkspace.Surface.Focus();
            return;
        }
        if(!connected||!SessionTargetBound||phoneControl==null||interactionCancel==null)return;
        ResetKeyboardScope(true);computerInput.CancelComposition();
        int generation=interactionGeneration;var control=phoneControl;var token=interactionCancel.Token;
        try {
            await control.SendKeyPressAsync(action==0?4:action==1?3:187,0,token);
            if(generation==interactionGeneration)Append("NAVIGATION=sent ACTION="+action);
        } catch(Exception ex) {
            if(generation==interactionGeneration&&!token.IsCancellationRequested){controlReady=false;Append("NAVIGATION=failed TYPE="+ex.GetType().Name);ShowActivity("导航未完成，请重试",3);}
        } finally {if(generation==interactionGeneration&&!closing)FocusPhoneInput();}
    }
    void ApplyPalette(){Theme.Apply(this);if(connectionHome.Pairing!=null)connectionHome.Pairing.ApplyPalette();if(titleBar.Parent!=this)Theme.Apply(titleBar);if(nav.Parent!=this)Theme.Apply(nav);fpsBadge.ForeColor=Theme.Muted;if(edgeChrome!=null)edgeChrome.ApplyPalette();}
    void BuildMenu() {
        if(menu!=null) menu.Dispose(); menu=new ContextMenuStrip();
        bool preparing=connectionWork!=null||iosSession!=null;
        bool isIos=connectionHome.Platform==PhonePlatform.Ios;
        if(!isIos) {
            var connection=Theme.Item("连接方式 · "+(preparing?"连接中":connected?(activeTarget.IsWireless?"无线":"有线"):"未连接"),"wifi");
            connection.Enabled=connectionHome.Platform.HasValue;
            string[] connections={"有线","无线"};
            for(int i=0;i<connections.Length;i++) {
                var mode=i==0?ConnectionMode.Usb:ConnectionMode.Wireless;
                var option=Theme.Item(connections[i],i==0?"cable":"wifi");option.Checked=prefs.Connection==(int)mode;option.Enabled=!preparing;
                option.ToolTipText=i==0?"使用 USB 数据线连接":"电脑与手机需在同一 Wi-Fi，首次可配对或用数据线设置";
                option.Click+=(s,e)=>SelectConnection(mode);connection.DropDownItems.Add(option);
            }
            menu.Items.Add(connection);
        }
        var returnHome=Theme.Item("返回主页","house",(s,e)=>ReturnToHome());returnHome.Enabled=connectionHome.Platform.HasValue;menu.Items.Add(returnHome);
        menu.Items.Add(Theme.Item("适合当前屏幕","maximize",(s,e)=>FitToCurrentScreen()));
        menu.Items.Add(Theme.Item("使用教程","info",(s,e)=>ShowConnectionGuide()));
        menu.Items.Add(new ToolStripSeparator());
        if(!isIos) {
            var quality=Theme.Item("画质","image");quality.Enabled=!preparing;string[] names={"流畅","默认","清晰"};
            foreach(int i in new[]{1,0,2}) { int q=i; var item=new ToolStripMenuItem(names[i]); item.Checked=prefs.Quality==i; item.Click+=(s,e)=>{prefs.Quality=q;SavePreferences();RestartAndroid();};quality.DropDownItems.Add(item); } menu.Items.Add(quality);
        }
        var night=Theme.Item("夜间模式","moon");night.Checked=prefs.DarkMode;night.Click+=(s,e)=>{prefs.DarkMode=!prefs.DarkMode;Theme.Dark=prefs.DarkMode;ApplyPalette();SavePreferences();};menu.Items.Add(night);
        if(!isIos) {
            var syncClipboard=Theme.Item("同步剪贴板","file-text",(s,e)=>ToggleClipboardSync());
            syncClipboard.Checked=prefs.SyncClipboard;syncClipboard.ToolTipText="连接期间自动双向同步新复制的文字";menu.Items.Add(syncClipboard);
        }
        var more=Theme.Item("更多设置","sliders-horizontal");menu.Items.Add(more);
        if(!isIos) {
            var sendFiles=Theme.Item("传文件…","file-text",(s,e)=>PickPhoneFiles());sendFiles.Enabled=connected;more.DropDownItems.Add(sendFiles);
            var receive=Theme.Item("从手机拖图","image",(s,e)=>ToggleImageEdge());
            receive.Checked=edgeVisible;receive.Enabled=connected&&SessionTargetBound;
            receive.ToolTipText="适用于支持跨应用拖放的图片。其他图片请用「分享 → 飞地」。";
            more.DropDownItems.Add(receive);
            var showFps=Theme.Item("显示帧率","gauge");showFps.Checked=prefs.ShowFps;showFps.ToolTipText="每秒更新；显示电脑实际投屏帧率，画面静止时降低是正常的";showFps.Click+=(s,e)=>{prefs.ShowFps=!prefs.ShowFps;SavePreferences();UpdateFpsBadge();};more.DropDownItems.Add(showFps);
            var audio=Theme.Item("手机声音","volume-2");audio.Enabled=!preparing;audio.ToolTipText="切换声音或画质会重新连接手机";audio.Checked=prefs.Audio;audio.Click+=(s,e)=>{prefs.Audio=!prefs.Audio;SavePreferences();RestartAndroid();};more.DropDownItems.Add(audio);
        } else if(iosWorkspace!=null&&iosWorkspace.Direct) {
            if(iosWorkspace.Streaming) {
                var receiver=Theme.Item(iosWorkspace.WaitingForMirror?"停止接收镜像":"手动投屏","wifi",(s,e)=>iosWorkspace.ToggleMirror());
                if(iosWorkspace.WaitingForMirror)receiver.ToolTipText="屏幕镜像中选择 "+iosWorkspace.ReceiverName;
                more.DropDownItems.Add(receiver);
            }
            more.DropDownItems.Add(Theme.Item("忘记直连设备","rotate-cw",(s,e)=>iosWorkspace.ForgetDirect()));
        } else if(iosWorkspace!=null&&iosWorkspace.Streaming) {
            if(iosWorkspace.BluetoothControl) {
                more.DropDownItems.Add(Theme.Item("恢复精准触控","rotate-cw",(s,e)=>iosWorkspace.RetryTouch()));
                more.DropDownItems.Add(iosWorkspace.Surface.CreateSpeedMenu());
            } else more.DropDownItems.Add(Theme.Item("蓝牙辅助控制","sliders-horizontal",(s,e)=>iosWorkspace.ShowPairing()));
        }
        var hideNav=Theme.Item("隐藏导航栏","panel-bottom");hideNav.Checked=prefs.HideNavigation;hideNav.Click+=(s,e)=>ToggleNavigation();more.DropDownItems.Add(hideNav);
        more.DropDownItems.Add(new ToolStripSeparator());
        if(!isIos) {
            var reconnect=Theme.Item("立即重新连接","rotate-cw",(s,e)=>RestartAndroid());reconnect.Enabled=!preparing;more.DropDownItems.Add(reconnect);
        }
        if(!isIos&&HasSavedWireless) {
            var forget=Theme.Item("忘记无线设备","wifi",(s,e)=>ForgetWirelessDevice());
            forget.ToolTipText="清除飞地保存的无线连接记录";more.DropDownItems.Add(forget);
        }
        more.DropDownItems.Add(Theme.Item("诊断与日志","file-text",(s,e)=>ShowLog()));
        more.DropDownItems.Add(Theme.Item("导出诊断","file-text",async (s,e)=>await ExportDiagnostics()));
        more.DropDownItems.Add(Theme.Item("关于飞地 Enclave","info",(s,e)=>{
            var iphone=File.Exists(Path.Combine(root,"components","ios","Enclave.iOS.Engine.exe"))
                ? "\niPhone 投屏基于 iPhoneMirror。\n基于 iUsbBridge，作者：RayrenSX。\nhttps://github.com/RayrenSX/iUsbBridge\n" : "";
            MessageBox.Show(this,"飞地 Enclave "+Theme.Version+"\n电脑上的手机工作区\n\nAndroid 投屏基于 scrcpy 5.0.1。"+iphone+
                "\n界面字体：MiSans（小米）。\n界面图标：Lucide（ISC/MIT）。\n\n第三方许可与来源见安装目录的说明。",
                "飞地 Enclave",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }));
        menu.Items.Add(Theme.Item("退出","log-out",(s,e)=>Close()));
        Theme.StyleMenu(menu);
        menu.Opening+=(s,e)=>{if(iosSession!=null)iosWorkspace.Surface.Release();};
        menu.Closed+=(s,e)=>{if(!closing&&IsHandleCreated)BeginInvoke(new Action(FocusPhoneInput));};
    }
    void ShowConnectionGuide(PhonePlatform? platform=null,ConnectionMode? mode=null) {
        var selected=platform??connectionHome.Platform??(PhonePlatform)prefs.Platform;
        var transport=mode??connectionHome.SelectedMode??(connectionHome.PairingActive
            ?ConnectionMode.Wireless:(ConnectionMode)(selected==PhonePlatform.Ios?prefs.IosConnection:prefs.Connection));
        using(var guide=new ConnectionGuide(Screen.FromControl(this).WorkingArea,selected,transport))
            guide.ShowDialog(this);
        if(!closing)FocusPhoneInput();
    }
    void ShowLog() {
        using(var f=new Form {Text="飞地 Enclave · 诊断与日志",Size=new Size(UiMetrics.Px(780),UiMetrics.Px(520)),MinimumSize=new Size(UiMetrics.Px(480),UiMetrics.Px(320)),StartPosition=FormStartPosition.CenterParent,Font=Theme.Body,BackColor=Theme.Surface,ForeColor=Theme.Text})
        using(var logFont=new Font("Consolas",10)) {
            Rectangle area=Screen.FromControl(this).WorkingArea;Size available=new Size(Math.Max(1,area.Width-UiMetrics.Px(24)),Math.Max(1,area.Height-UiMetrics.Px(24)));
            f.MinimumSize=new Size(Math.Min(f.MinimumSize.Width,available.Width),Math.Min(f.MinimumSize.Height,available.Height));f.Size=new Size(Math.Min(f.Width,available.Width),Math.Min(f.Height,available.Height));
            var box=new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,Font=logFont,WordWrap=false,BorderStyle=BorderStyle.None,BackColor=Theme.Surface,ForeColor=Theme.Text};
            var content=new Panel {Dock=DockStyle.Fill,Padding=new Padding(UiMetrics.Px(16))};content.Controls.Add(box);f.Controls.Add(content);
            var actions=new FlowLayoutPanel {Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,Height=UiMetrics.Px(56),Padding=new Padding(UiMetrics.Px(12),UiMetrics.Px(6),UiMetrics.Px(12),UiMetrics.Px(6)),BackColor=Theme.Surface};
            Button done=DiagnosticButton("关闭"),save=DiagnosticButton("导出诊断"),copy=DiagnosticButton("复制"),refresh=DiagnosticButton("刷新");
            done.Click+=(s,e)=>f.Close();save.Click+=async (s,e)=>await ExportDiagnostics(f);
            copy.Click+=(s,e)=>{try{Clipboard.SetText(box.Text);}catch{MessageBox.Show(f,"暂时无法复制，请使用导出诊断。","飞地 Enclave");}};
            refresh.Click+=(s,e)=>box.Text=DiagnosticSnapshot();
            actions.Controls.AddRange(new Control[]{done,save,copy,refresh});f.Controls.Add(actions);box.Text=DiagnosticSnapshot();f.ShowDialog(this);
        }
    }
    static Button DiagnosticButton(string text){return new Button {Text=text,AutoSize=false,Size=new Size(UiMetrics.Px(104),UiMetrics.Px(36)),FlatStyle=FlatStyle.Flat,BackColor=Theme.Surface,ForeColor=Theme.Text,Cursor=Cursors.Hand};}
    internal string DiagnosticSnapshot(string deviceDetails="") {
        string current;lock(logLock)current=log.ToString();
        var details=new StringBuilder();details.AppendLine("飞地版本："+Theme.Version+"；scrcpy：5.0.1");
        details.AppendLine("采集时间："+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
        details.AppendLine("系统："+Environment.OSVersion.VersionString+"；64位进程："+Environment.Is64BitProcess+"；显示缩放："+UiMetrics.Scale);
        bool ios=connectionHome.Platform==PhonePlatform.Ios;
        bool streaming=ios?iosSession!=null&&iosWorkspace.Streaming:connected;
        var transport=connectionHome.SelectedMode??(ConnectionMode)(ios?prefs.IosConnection:prefs.Connection);
        details.AppendLine("选择方式："+(!connectionHome.Platform.HasValue?"未选择":(ios?"iOS ":"Android ")+(transport==ConnectionMode.Wireless?"无线":"有线"))+"；状态："+(connectionWork!=null?"准备连接":streaming?"投屏已接入":awaitingChoice?"连接首页":"等待投屏"));
        details.AppendLine("投屏引擎："+(iosSession!=null?"iOS":mirror!=null?"Android":!retiring.IsCompleted?"正在收尾":"未运行"));
        if(!ios)details.AppendLine("画质："+new[]{"流畅","默认","清晰"}[prefs.Quality]+"；声音："+prefs.Audio+"；夜间模式："+prefs.DarkMode);
        details.AppendLine("投屏区域："+video.ClientSize+"；工作区尺寸："+Screen.FromControl(this).WorkingArea.Size+"；熄屏："+asleep);
        if(connected)details.AppendLine("本次 Android 会话鼠标："+video.MouseSummary);
        int fps=Interlocked.CompareExchange(ref renderedFps,0,0);bool fresh=DateTime.UtcNow.Ticks-Interlocked.Read(ref fpsUpdatedTicks)<TimeSpan.FromSeconds(3).Ticks;
        details.AppendLine("最近投屏帧率："+(fresh&&fps>=0?fps+" FPS":"暂无有效数据")+"；最近失败："+(lastFailure.Length==0?"无":lastFailure.Replace("\n"," / ")));
        details.AppendLine("最近内核错误："+(lastCoreError.Length==0?"无":lastCoreError));
        details.AppendLine("本地日志检查点："+(checkpoints.Failed?"写入失败，导出仍使用内存中的最新记录":"可用"));
        if(connected)details.AppendLine("电脑输入法：启用；辅助通道："+(controlReady?"已准备":"按需准备")+"；文件传输："+(transferBusy?"进行中":"空闲")+"；排队文件数："+fileQueue.Count);
        if(child!=IntPtr.Zero){Native.Rect actual;Rectangle expected=video.RectangleToScreen(video.ClientRectangle);if(Native.GetWindowRect(child,out actual))details.AppendLine("视频子窗口：存在；父级正确："+(Native.GetParent(child)==video.Handle)+"；位置偏差："+(actual.Left-expected.Left)+","+(actual.Top-expected.Top)+"；尺寸："+(actual.Right-actual.Left)+"x"+(actual.Bottom-actual.Top));}
        using(var process=Process.GetCurrentProcess()){details.AppendLine("进程内存："+(process.WorkingSet64/1024/1024)+" MB；累计CPU："+(long)process.TotalProcessorTime.TotalMilliseconds+" ms");}
        if(deviceDetails.Length>0)details.AppendLine(deviceDetails);
        return DiagnosticReport.Build(details.ToString(),current,previousLog);
    }
    async Task ExportDiagnostics(IWin32Window owner=null) {
        if(exportBusy||closing)return;exportBusy=true;
        try {
        using(var save=new SaveFileDialog {Title="导出飞地诊断",Filter="文本文件 (*.txt)|*.txt",FileName="飞地诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",DefaultExt="txt",AddExtension=true,OverwritePrompt=true}) {
            if(save.ShowDialog(owner??this)!=DialogResult.OK)return;
            try {
                int generation=sessionGeneration;var target=connected?activeTarget:DeviceTarget.Usb;
                var platform=connectionHome.Platform;
                string deviceDetails=await Task.Run(()=>{
                    if(platform!=PhonePlatform.Android)return platform.HasValue?"设备平台：iOS":"设备平台：未选择";
                    string model=AdbCommand.Run(Path.Combine(core,"adb.exe"),target.Selector+" shell getprop ro.product.model",1200,CancellationToken.None);
                    string android=AdbCommand.Run(Path.Combine(core,"adb.exe"),target.Selector+" shell getprop ro.build.version.release",1200,CancellationToken.None);
                    return "手机型号："+(model??"未读取").Trim()+"；Android："+(android??"未读取").Trim();
                });
                if(IsDisposed)return;
                if(generation!=sessionGeneration)deviceDetails="手机信息：连接会话已变化，本次未采用。";
                string report=DiagnosticSnapshot(deviceDetails);
                using(var sha=SHA256.Create())using(var input=File.OpenRead(Application.ExecutablePath))report+="\r\n程序SHA-256："+BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")+"\r\n";
                File.WriteAllText(save.FileName,report,new UTF8Encoding(true));
            } catch {if(!IsDisposed)MessageBox.Show(this,"诊断文件未保存，请检查所选文件夹后重试。","飞地 Enclave",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        }
        } finally {exportBusy=false;}
    }
    static string ReadPreviousLog(string path){try{var file=new FileInfo(path);return file.Exists&&file.Length<=256000?File.ReadAllText(path,Encoding.UTF8):"";}catch{return "";}}
    void SavePreferences() { try {var r=edgeChrome!=null?edgeChrome.PhoneBounds:(WindowState==FormWindowState.Normal?Bounds:RestoreBounds);prefs.X=r.X;prefs.Y=r.Y;prefs.Width=r.Width;prefs.Height=r.Height;using(var f=File.Create(Path.Combine(data,"settings.xml")))new XmlSerializer(typeof(Preferences)).Serialize(f,prefs);}catch(Exception ex){Append(ex.Message);} }
    void FlushLog() {lock(logLock){checkpoints.Save(log.ToString());logDirty=0;Interlocked.Exchange(ref lastLogFlushTicks,DateTime.UtcNow.Ticks);}}
    internal void DrainLog(){checkpoints.Drain(1500);}
    void OnClosing(object sender,FormClosingEventArgs e) {
        closing=true;
        if(activation!=null)activation.Unregister(null);
        if(edgeChrome!=null)edgeChrome.Dispose();
        SavePreferences();StopMirror();timer.Dispose();FlushLog();DrainLog();
    }
}
