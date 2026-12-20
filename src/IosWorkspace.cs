using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Globalization;

// iOS-only surface. It never shares Android capture, IME or control state.
sealed class IosWorkspace : UserControl {
    enum TouchRoute { Cable, Wireless, Setup, Tethered, Bluetooth }
    internal readonly IosVideoSurface Surface=new IosVideoSurface {Dock=DockStyle.Fill};
    readonly Panel page=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
    readonly FlowLayoutPanel content=new FlowLayoutPanel {FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true};
    readonly Label heading=new Label {AutoSize=false,TextAlign=ContentAlignment.MiddleCenter};
    readonly Label note=new Label {AutoSize=false,TextAlign=ContentAlignment.MiddleCenter};
    readonly FlowLayoutPanel choices=new FlowLayoutPanel {AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
    readonly Button back=new Button {Text="返回",FlatStyle=FlatStyle.Flat};
    readonly LinkLabel guide=new LinkLabel {Text="使用教程",TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline};
    readonly TableLayoutPanel actions=new TableLayoutPanel {ColumnCount=2,RowCount=1,Margin=Padding.Empty};
    readonly Button enable=new Button {Text="连接触控",FlatStyle=FlatStyle.Flat,Visible=false};
    bool selecting,showingAppleSupport,setupFinished;
    string recoveryAction="";
    int nextTouchRequest,activeTouchRequest;
    ConnectionMode captureMode;
    TouchRoute route;
    internal bool Streaming {get;private set;}
    internal bool Controlled {get;private set;}
    internal bool Direct {get;private set;}
    internal bool WaitingForMirror {get;private set;}
    internal string ReceiverName {get;private set;}
    bool confirmingMirror;
    public event Action<string> Notice;
    bool directSaved,sessionActive,manualChoice;
    internal bool CanGoBack {get{return Controlled&&Surface.Absolute;}}
    internal bool BluetoothControl {get{return Controlled&&route==TouchRoute.Bluetooth;}}
    internal string LastError {get;private set;}
    public event Action<string> Command;
    public event Action BackRequested,ControlChanged,AppleSupportRequested;
    public event Action<ConnectionMode> GuideRequested;
    public event Action<int,int> VideoSize;
    public IosWorkspace() {
        Dock=DockStyle.Fill;Visible=false;LastError="";
        heading.Font=AppFonts.Create(18);note.Font=Theme.Body;
        heading.Margin=note.Margin=choices.Margin=back.Margin=Padding.Empty;
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        back.Dock=guide.Dock=DockStyle.Fill;guide.Margin=Padding.Empty;
        guide.Font=Theme.Title;
        actions.Controls.Add(back,0,0);actions.Controls.Add(guide,1,0);
        content.Controls.Add(heading);content.Controls.Add(note);content.Controls.Add(choices);content.Controls.Add(actions);
        page.Controls.Add(content);Controls.Add(Surface);Controls.Add(page);Controls.Add(enable);
        enable.Font=back.Font=Theme.Body;
        enable.FlatAppearance.BorderSize=back.FlatAppearance.BorderSize=0;
        enable.Cursor=back.Cursor=Cursors.Hand;
        enable.Click+=(s,e)=>ShowTouchRecovery();
        guide.LinkClicked+=(s,e)=>{if(GuideRequested!=null)GuideRequested(captureMode);};
        back.Click+=(s,e)=>{
            if(confirmingMirror){ToggleMirror();return;}
            if(!Streaming){if(BackRequested!=null)BackRequested();return;}
            if(route==TouchRoute.Bluetooth){Send("BLUETOOTH_STOP");route=DefaultTouch;}
            CancelTouch();ShowVideo();
        };
        Surface.Command+=Send;
        Surface.Resize+=(s,e)=>{if(Visible)Send("SIZE "+Surface.Width+" "+Surface.Height);};
        Resize+=(s,e)=>Arrange();
    }
    void Send(string value){var action=Command;if(action!=null)action(value);}
    internal void Begin(ConnectionMode mode,bool manual=false) {
        captureMode=mode;
        manualChoice=manual;
        sessionActive=true;Direct=directSaved=WaitingForMirror=confirmingMirror=false;ReceiverName="";
        Streaming=selecting=setupFinished=false;LastError=recoveryAction="";
        nextTouchRequest=activeTouchRequest=0;route=DefaultTouch;
        SetControl(false,false);
        Visible=true;BringToFront();Theme.Apply(this);
        if(mode==ConnectionMode.Wireless)ShowPage("连接 iPhone","正在检查连接…");
        else ShowCapturePage();
    }
    TouchRoute DefaultTouch {get{return captureMode==ConnectionMode.Usb?TouchRoute.Cable:TouchRoute.Wireless;}}
    void ShowCapturePage(){
        ShowPage("连接 iPhone",captureMode==ConnectionMode.Usb
            ?"接上数据线并解锁 iPhone。":"在 iPhone 打开「屏幕镜像」，选择「Enclave iOS」。");
    }
    void DirectOptions(string message) {
        WaitingForMirror=confirmingMirror=false;ReceiverName="";
        ShowPage(directSaved?"连接 iPhone":"首次无线连接",message);
        if(directSaved)AddChoice("重新连接","",()=>StartDirect(false,true));
        AddChoice("用数据线设置",directSaved?"重新确认这台 iPhone":"首次确认，以后可无线直连",()=>StartDirect(true));
        AddChoice("屏幕镜像","从 iPhone 发起投屏",SwitchToAirPlay);
        Arrange();
    }
    void StartDirect(bool setup,bool wake=false) {
        CancelTouch();Streaming=false;route=setup?TouchRoute.Setup:TouchRoute.Wireless;
        LastError=recoveryAction="";
        activeTouchRequest=++nextTouchRequest;
        ShowPage(setup?"确认 iPhone":"正在连接",setup?"接上数据线并解锁 iPhone。":"正在寻找已确认的 iPhone…");
        if(!setup)AddChoice("改用屏幕镜像","",SwitchToAirPlay);
        Arrange();
        Send((setup?"DIRECT_SETUP ":"DIRECT_START ")+activeTouchRequest+" AUTO"+(!setup&&wake?" WAKE":""));
    }
    internal void SwitchToAirPlay() {
        if(!Direct)return;
        CancelTouch();Streaming=Direct=WaitingForMirror=confirmingMirror=false;
        ShowPage("屏幕镜像","正在准备接收画面…");
        Send("AIRPLAY");
    }
    internal void ToggleMirror() {
        if(!Direct||!Streaming||activeTouchRequest==0)return;
        Send((WaitingForMirror?"MIRROR_CANCEL ":"MIRROR_LISTEN ")+activeTouchRequest);
    }
    void MirrorNotice(string status) {
        WaitingForMirror=status=="listening";
        ReceiverName=WaitingForMirror?"Enclave iOS":"";
        if(confirmingMirror){
            confirmingMirror=false;SetControl(true,true);ShowVideo();
        }
        string message=status=="listening"?"在画面里打开屏幕镜像，选 Enclave iOS":
            status=="different"?"另一台 iPhone 正在投屏，已保留直连":
            status=="cancelled"?"已保留直连":"未接入镜像，已保留直连";
        if(Notice!=null)Notice(message);
    }
    internal void ForgetDirect() {
        if(!Direct)return;
        CancelTouch();Streaming=WaitingForMirror=confirmingMirror=false;
        ShowPage("连接 iPhone","正在清除直连选择…");Send("DIRECT_FORGET");
    }
    void Arrange() {
        Surface.Bounds=ClientRectangle;
        int width=Math.Max(100,Math.Min(UiMetrics.Px(304),Width-UiMetrics.Px(48)));
        int textHeight=TextRenderer.MeasureText(note.Text,note.Font,new Size(width,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPadding).Height;
        content.Width=width;heading.Size=new Size(width,UiMetrics.Px(50));note.Size=new Size(width,Math.Max(UiMetrics.Px(54),textHeight+UiMetrics.Px(24)));
        choices.Width=width;actions.Size=new Size(width,UiMetrics.Px(42));
        foreach(Control row in choices.Controls)row.Width=width;
        content.Location=new Point(Math.Max(0,(Width-width)/2),Math.Max(UiMetrics.Px(16),(Height-content.Height)/2));
        int buttonWidth=Math.Min(width,UiMetrics.Px(110));
        enable.SetBounds(Math.Max(0,(Width-buttonWidth)/2),Math.Max(0,Height-UiMetrics.Px(70)),buttonWidth,UiMetrics.Px(38));
    }
    void ClearChoices(){while(choices.Controls.Count>0){var row=choices.Controls[0];choices.Controls.Remove(row);row.Dispose();}}
    void AddChoice(string title,string description,Action click) {
        var row=new ConnectionRow(ConnectionMode.Usb) {Width=content.Width,Height=UiMetrics.Px(68),ScaleFactor=UiMetrics.Scale,Margin=new Padding(0,0,0,UiMetrics.Px(10))};
        row.SetOption(title,description,null);row.Click+=(s,e)=>click();choices.Controls.Add(row);
    }
    void SetControl(bool ready,bool precise) {
        bool changed=Controlled!=ready || Surface.Absolute!=(ready&&precise);
        if(Controlled&&!ready)Surface.Release();
        Controlled=Surface.Controlled=ready;
        Surface.Absolute=ready&&precise;
        if(changed&&ControlChanged!=null)ControlChanged();
    }
    void CancelTouch() {
        SetControl(false,false);
        if(activeTouchRequest==0)return;
        var request=activeTouchRequest;activeTouchRequest=0;
        Send("TOUCH_CANCEL "+request);
    }
    void ShowPage(string title,string description) {
        ClearChoices();choices.Enabled=true;showingAppleSupport=false;
        heading.Text=title;note.Text=description;
        back.Text=Streaming?"仅投屏":"返回";Surface.Visible=enable.Visible=false;
        page.Visible=true;page.BringToFront();Arrange();
    }
    void ShowVideo() {
        showingAppleSupport=false;page.Visible=false;Surface.Visible=true;
        enable.Text=activeTouchRequest!=0?"正在连接触控":"连接触控";
        enable.Enabled=activeTouchRequest==0;
        enable.Visible=!Controlled&&route!=TouchRoute.Bluetooth;
        enable.BringToFront();
        Surface.Focus();
    }
    void StartDefaultTouch(){StartTouch(DefaultTouch);}
    internal void RetryTouch(){StartDefaultTouch();}
    bool ResumeAfterCableLoss(){
        // AirPlay keeps the same source. Only a live, confirmed USB session
        // may hand off once. The engine resolves the saved mirror binding.
        if(!Streaming||Direct||!Controlled||captureMode!=ConnectionMode.Wireless||
           route!=TouchRoute.Tethered||!setupFinished)return false;
        StartTouch(TouchRoute.Wireless);
        return true;
    }
    void StartTouch(TouchRoute mode) {
        if(!Streaming)return;
        CancelTouch();route=mode;LastError=recoveryAction="";
        if(mode==TouchRoute.Setup)
            ShowPage("首次连接","接上数据线，解锁 iPhone。\n选中正在投屏的这一台。");
        activeTouchRequest=++nextTouchRequest;
        if(mode!=TouchRoute.Setup)ShowVideo();
        Send("TOUCH_LIST "+(mode==TouchRoute.Wireless?"wireless":mode==TouchRoute.Tethered?"tethered":"usb")+" "+activeTouchRequest);
    }
    void ShowTouchRecovery() {
        if(!Streaming)return;
        if(recoveryAction=="apple"){ShowAppleSupport();return;}
        bool wireless=captureMode==ConnectionMode.Wireless;
        bool firstSetup=wireless&&recoveryAction=="setup"&&!setupFinished;
        ShowPage(firstSetup?"首次连接":"连接触控",LastError.Length==0?"重新连接 iPhone 的鼠标控制。":LastError);
        if(!firstSetup)AddChoice("重试","",()=>StartTouch(route==TouchRoute.Bluetooth?DefaultTouch:route));
        if(wireless&&route!=TouchRoute.Setup)
            AddChoice("用数据线设置","允许这台电脑通过 Wi-Fi 操控",()=>StartTouch(TouchRoute.Setup));
        if(wireless&&setupFinished&&route!=TouchRoute.Setup)
            AddChoice("用数据线操作","保留当前无线画面",()=>StartTouch(TouchRoute.Tethered));
        Arrange();
    }
    internal void ShowPairing() {
        if(!Streaming||Direct)return;
        CancelTouch();route=TouchRoute.Bluetooth;
        ShowPage("蓝牙辅助控制","iPhone「辅助触控 → 设备」中配对这台电脑。");
        Send("BLUETOOTH");
    }
    void ShowAppleSupport() {
        ShowPage("连接准备","缺少「Apple 设备」时，点安装即同意微软商店和应用条款，并从商店安装。");
        showingAppleSupport=true;
        AddChoice("安装连接组件","",()=>{
            choices.Enabled=false;note.Text="正在准备「Apple 设备」…";Arrange();
            if(AppleSupportRequested!=null)AppleSupportRequested();
        });
        Arrange();
    }
    internal void FinishAppleSupport(int result) {
        if(!showingAppleSupport)return;
        choices.Enabled=true;
        if(result==0) {
            if(Direct)StartDirect(true);
            else if(Streaming)StartTouch(captureMode==ConnectionMode.Wireless?TouchRoute.Setup:DefaultTouch);
            else {ShowCapturePage();Send("REFRESH_DEVICES");}
            return;
        }
        note.Text=result==10?"重启电脑后，再连接 iPhone。":result==11?"安装已取消。需要时可以重新准备。":
            result==21?"请在微软商店安装「Apple 设备」，然后回来点重试。":
            result==22?"「Apple 设备」已安装。请打开一次，解锁 iPhone 并重新插线，再点重试。":
            result==23?"有其他程序占用了 Apple 连接服务。关闭其他手机管理工具后重试。":
            result==24?"Apple USB 驱动未准备好。请检查 Windows 更新和网络后重试。":
            "连接组件未能准备好，请导出诊断。";
        ClearChoices();
        AddChoice("重试","",()=>{choices.Enabled=false;note.Text="正在检查连接…";Arrange();if(AppleSupportRequested!=null)AppleSupportRequested();});
        if(result==21)AddChoice("打开微软商店","Apple 设备",OpenAppleStore);
        Arrange();
    }
    internal static void OpenAppleStore(){
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-windows-store://pdp/?ProductId=9NP83LWLPZ9K"){UseShellExecute=true});}
        catch(System.ComponentModel.Win32Exception){}
    }
    static string Decode(string value){return Encoding.UTF8.GetString(Convert.FromBase64String(value));}
    void SelectCapture(string revision,int index) {
        selecting=true;choices.Enabled=false;
        note.Text="正在连接…";Arrange();
        Send("SELECT "+revision+" "+index);
    }
    internal void Accept(string line) {
        if(!sessionActive)return;
        var parts=line.Split(' ');
        try {
            int request;
            bool currentTouch=activeTouchRequest!=0&&parts.Length>=2&&int.TryParse(parts[1],out request)&&request==activeTouchRequest;
            if((line=="DIRECT_OFFER saved"||line=="DIRECT_OFFER setup")&&captureMode==ConnectionMode.Wireless&&!Streaming&&activeTouchRequest==0) {
                Direct=true;directSaved=line=="DIRECT_OFFER saved";
                if(directSaved)StartDirect(false,manualChoice);
                else DirectOptions("手机和电脑连接同一 Wi-Fi。");
            } else if(parts[0]=="DIRECT_LOCKED"&&parts.Length==2&&Direct&&currentTouch&&!Streaming&&route==TouchRoute.Wireless) {
                heading.Text="iPhone 已锁定";
                note.Text="解锁后自动继续。看不到密码界面时，请在手机上解锁。";
                Arrange();
            } else if(line=="AIRPLAY_ACTIVE"&&!Direct&&!Streaming&&captureMode==ConnectionMode.Wireless) {
                ShowCapturePage();
            } else if(parts[0]=="DIRECT_PREPARED"&&Direct&&currentTouch) {
                directSaved=true;route=TouchRoute.Wireless;
                ShowPage("已确认 iPhone","正在连接…");
                AddChoice("改用屏幕镜像","",SwitchToAirPlay);Arrange();
            } else if(parts[0]=="MIRROR_NOTICE"&&parts.Length==4&&Direct&&Streaming&&currentTouch&&
                      (parts[2]=="automatic"||parts[2]=="manual")) {
                ReceiverName=Decode(parts[3]);WaitingForMirror=true;
                if(parts[2]=="manual"&&Notice!=null)Notice("可在屏幕镜像中选 "+ReceiverName);
            } else if(parts[0]=="MIRROR_NOTICE"&&parts.Length==3&&Direct&&Streaming&&currentTouch) {
                MirrorNotice(parts[2]);
            } else if(parts[0]=="MIRROR_OPTIONS"&&parts.Length>=4&&Direct&&WaitingForMirror&&Streaming&&currentTouch) {
                confirmingMirror=true;SetControl(false,false);
                ShowPage("确认镜像","请只选择当前直连的这台 iPhone。");
                back.Text="保留直连";
                for(int i=3;i<parts.Length;i++){
                    int index=i-3;
                    AddChoice(Decode(parts[i]),"确认是同一台 iPhone",()=>{
                        choices.Enabled=false;note.Text="正在切换画面…";
                        Send("MIRROR_SELECT "+parts[1]+" "+parts[2]+" "+index);
                    });
                }
                Arrange();
            } else if(parts[0]=="MIRROR_STREAM"&&parts.Length==4&&Direct&&WaitingForMirror&&Streaming&&currentTouch) {
                int width,height;
                if(!int.TryParse(parts[2],out width)||!int.TryParse(parts[3],out height)||width<1||height<1)return;
                Direct=WaitingForMirror=confirmingMirror=false;ReceiverName="";
                if(VideoSize!=null)VideoSize(width,height);
                SetControl(true,true);ShowVideo();
            } else if(parts[0]=="DIRECT_STREAM"&&parts.Length==4&&Direct&&currentTouch&&route==TouchRoute.Wireless) {
                int width,height;
                if(!int.TryParse(parts[2],out width)||!int.TryParse(parts[3],out height)||width<1||height<1||width>8192||height>8192)return;
                if(VideoSize!=null)VideoSize(width,height);
                if(!Streaming){Streaming=true;SetControl(true,true);ShowVideo();}
            } else if(parts[0]=="APPLE_SUPPORT"&&((parts.Length==1&&!Streaming&&captureMode==ConnectionMode.Usb)||currentTouch)) {
                if(!Streaming)selecting=false;
                CancelTouch();ShowAppleSupport();
            } else if(parts[0]=="DEVICES"&&!Direct&&!Streaming&&parts.Length>=3) {
                if(selecting)return;
                bool hasDevice=parts[2].Length!=0;
                if(showingAppleSupport&&!hasDevice)return;
                ShowCapturePage();
                if(captureMode==ConnectionMode.Wireless&&parts.Length==3&&hasDevice)SelectCapture(parts[1],0);
                else {
                    for(int i=2;i<parts.Length;i++){
                        if(parts[i].Length==0)continue;
                        int index=i-2;string revision=parts[1];
                        AddChoice(Decode(parts[i]),"开始连接",()=>SelectCapture(revision,index));
                    }
                }
                Arrange();
            } else if(parts[0]=="USB_TRUST"&&!Streaming) {
                note.Text="请在 iPhone 上点「信任」。";Arrange();
            } else if(line=="USB_CAPTURE_PREPARING"&&captureMode==ConnectionMode.Usb&&selecting&&!Streaming) {
                note.Text="正在准备有线画面。请留意 Windows 的授权提示。";Arrange();
            } else if(parts[0]=="STREAM"&&!Direct&&parts.Length==3) {
                int width,height;if(!int.TryParse(parts[1],out width)||!int.TryParse(parts[2],out height)||width<=0||height<=0)return;
                if(VideoSize!=null)VideoSize(width,height);
                if(!Streaming) {Streaming=true;StartDefaultTouch();}
            } else if(parts[0]=="CLIENTS"&&Streaming&&route==TouchRoute.Bluetooth&&page.Visible) {
                ClearChoices();
                for(int i=2;i<parts.Length;i++){
                    if(parts[i].Length==0)continue;
                    int index=i-2;string revision=parts[1];
                    AddChoice(Decode(parts[i]),"连接",()=>Send("BIND "+revision+" "+index));
                }
                Arrange();
            } else if(parts[0]=="TOUCH_DEVICES"&&currentTouch&&route==TouchRoute.Setup) {
                ClearChoices();
                for(int i=2;i<parts.Length;i++){
                    if(parts[i].Length==0)continue;
                    int index=i-2;string revision=parts[1];
                    AddChoice(Decode(parts[i]),Direct?"设置无线直连":"确认是同一台 iPhone",()=>{
                        Send("TOUCH_BIND "+revision+" "+index);
                        note.Text="如有提示，请在 iPhone 上点「信任」。";choices.Enabled=false;Arrange();
                    });
                }
                if(choices.Controls.Count==0) {
                    note.Text="请接上数据线并解锁 iPhone。";
                    AddChoice("重新查找","",()=>{if(Direct)StartDirect(true);else StartTouch(TouchRoute.Setup);});
                    if(Direct)AddChoice("改用屏幕镜像","",SwitchToAirPlay);
                }
                Arrange();
            } else if(parts[0]=="TOUCH_ERROR"&&(parts.Length==3||parts.Length==4)&&currentTouch) {
                if(ResumeAfterCableLoss())return;
                LastError=Decode(parts[2]);recoveryAction=parts.Length==4?parts[3]:"retry";
                CancelTouch();
                if(Direct){Streaming=false;if(recoveryAction=="apple")ShowAppleSupport();else DirectOptions(LastError);}
                else ShowTouchRecovery();
            } else if(parts[0]=="TOUCH_CONTROL"&&!Direct&&parts.Length==3&&currentTouch) {
                bool ready=parts[2]=="1";
                if(ready&&route==TouchRoute.Setup) {setupFinished=true;route=TouchRoute.Tethered;}
                if(ready) {SetControl(true,true);ShowVideo();}
                else {
                    if(ResumeAfterCableLoss())return;
                    CancelTouch();
                    LastError="触控已断开，请重试。";recoveryAction="retry";ShowTouchRecovery();
                }
            } else if(parts[0]=="CONTROL"&&parts.Length==2&&Streaming&&route==TouchRoute.Bluetooth) {
                bool ready=parts[1]=="1";
                SetControl(ready,false);
                if(ready&&page.Visible)ShowVideo();
                if(!ready&&!page.Visible) {LastError="蓝牙已断开，可恢复精准触控。";ShowTouchRecovery();}
            } else if(parts[0]=="ERROR"&&parts.Length==2) {
                LastError=Decode(parts[1]);
                selecting=false;CancelTouch();
                if(Direct){Streaming=false;DirectOptions(LastError);return;}
                ShowPage("连接需要处理",LastError);
                if(!Streaming)AddChoice("重试","",()=>{ShowCapturePage();Send("REFRESH_DEVICES");});
                Arrange();
            }
        }catch(FormatException){} // Reject malformed engine events without altering other sessions.
    }
    internal void End(){sessionActive=false;CancelTouch();Direct=Streaming=WaitingForMirror=confirmingMirror=false;Visible=false;}
    protected override void Dispose(bool disposing){if(disposing)heading.Font.Dispose();base.Dispose(disposing);}
}

sealed class IosVideoSurface : Control {
    public event Action<string> Command;
    public bool Controlled;
    internal bool Absolute;
    bool touching;
    Point touchPosition;
    Point previous;bool positioned;byte buttons;
    double pointerSpeed=0.5,remainderX,remainderY;
    internal double PointerSpeed {get{return pointerSpeed;}set{pointerSpeed=Math.Max(0.1,Math.Min(1,value));remainderX=remainderY=0;}}
    internal ToolStripMenuItem CreateSpeedMenu() {
        var menu=Theme.Item("指针速度","sliders-horizontal");
        string[] names={"慢速","适中","原速"};double[] speeds={0.25,0.5,1};
        for(int i=0;i<names.Length;i++) {
            double speed=speeds[i];var item=Theme.Item(names[i],null);item.Checked=PointerSpeed==speed;
            item.Click+=(s,e)=>{PointerSpeed=speed;foreach(ToolStripMenuItem choice in menu.DropDownItems)choice.Checked=choice==item;};
            menu.DropDownItems.Add(item);
        }
        return menu;
    }
    public IosVideoSurface(){SetStyle(ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Arrow;BackColor=Color.Black;}
    void Send(string value){if(Command!=null)Command(value);}
    void Touch(string action,Point point) {
        touchPosition=point;
        double x=Math.Max(0,Math.Min(1,(double)point.X/Math.Max(1,ClientSize.Width-1))),y=Math.Max(0,Math.Min(1,(double)point.Y/Math.Max(1,ClientSize.Height-1)));
        Send("TOUCH "+action+" "+x.ToString("R",CultureInfo.InvariantCulture)+" "+y.ToString("R",CultureInfo.InvariantCulture));
    }
    internal void Release(){if(touching){touching=false;Touch("up",touchPosition);}Send("RELEASE");buttons=0;positioned=false;remainderX=remainderY=0;Capture=false;}
    protected override void OnMouseEnter(EventArgs e){positioned=false;remainderX=remainderY=0;base.OnMouseEnter(e);}
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(Absolute){if(Controlled&&touching)Touch("move",e.Location);return;}
        if(Controlled&&positioned){
            double x=(e.X-previous.X)*pointerSpeed+remainderX,y=(e.Y-previous.Y)*pointerSpeed+remainderY;
            int dx=(int)Math.Truncate(x),dy=(int)Math.Truncate(y);remainderX=x-dx;remainderY=y-dy;
            if(dx!=0||dy!=0)Send("MOUSE "+dx+" "+dy+" "+buttons+" 0");
        }
        previous=e.Location;positioned=true;
    }
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(!Controlled)return;if(Absolute){if(e.Button!=MouseButtons.Left)return;Focus();Capture=true;touching=true;Touch("down",e.Location);return;}Focus();Capture=true;previous=e.Location;positioned=true;buttons|=(byte)(e.Button==MouseButtons.Left?1:e.Button==MouseButtons.Right?2:4);Send("MOUSE 0 0 "+buttons+" 0");}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(Absolute){if(e.Button==MouseButtons.Left&&touching){touching=false;Touch("up",e.Location);Capture=false;}return;}buttons&=(byte)~(e.Button==MouseButtons.Left?1:e.Button==MouseButtons.Right?2:4);if(Controlled)Send("MOUSE 0 0 "+buttons+" 0");if(buttons==0)Capture=false;}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture&&(buttons!=0||touching))Release();}
    protected override void OnLostFocus(EventArgs e){Release();base.OnLostFocus(e);}
    protected override void WndProc(ref Message message) {
        if(MirrorMouseRoute.IsWheel(message.Msg)){
            message.Result=IntPtr.Zero;
            return;
        }
        base.WndProc(ref message);
    }
    protected override bool IsInputKey(Keys keyData){return true;}
    internal static int Usage(Keys key){int k=(int)key;if(k>=65&&k<=90)return k-65+4;if(k>=49&&k<=57)return k-49+30;if(k==48)return 39;switch(key){case Keys.Enter:return 40;case Keys.Escape:return 41;case Keys.Back:return 42;case Keys.Tab:return 43;case Keys.Space:return 44;case Keys.Right:return 79;case Keys.Left:return 80;case Keys.Down:return 81;case Keys.Up:return 82;case Keys.Delete:return 76;default:return 0;}}
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);int usage=Usage(e.KeyCode);if(Controlled&&usage!=0&&!e.Alt){Send("KEY "+((e.Control?1:0)|(e.Shift?2:0))+" "+usage);e.Handled=e.SuppressKeyPress=true;}}
    protected override void OnKeyUp(KeyEventArgs e){base.OnKeyUp(e);if(Controlled)Send("KEY 0 0");}
}
