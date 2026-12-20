using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// The UI owns the current session. Retiring workers only receive their own
// handles; they never read or reset the next session's controls.
partial class MainWindow {
    readonly object outputGate=new object();
    Task retiring=Task.FromResult(0);
    Task wirelessWork;
    RegisteredWaitHandle activation;

    void ListenForActivation() {
        if(Program.ActivateEvent==null)return;
        activation=ThreadPool.RegisterWaitForSingleObject(Program.ActivateEvent,(state,timeout)=>{
            try {
                BeginInvoke(new Action(()=>{
                    if(closing||IsDisposed)return;
                    if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                    Show();Activate();Native.SetForegroundWindow(Handle);
                }));
            } catch(InvalidOperationException) { /* Window closed while posting. */ }
        },null,Timeout.Infinite,false);
    }

    internal IosWorkspace EnsureIosWorkspace() {
        if(iosWorkspace!=null)return iosWorkspace;
        var page=new IosWorkspace();
        video.Controls.Add(page);
        page.Command+=command=>{if(iosSession!=null)iosSession.Send(command);};
        page.BackRequested+=ReturnToHome;
        page.GuideRequested+=mode=>ShowConnectionGuide(PhonePlatform.Ios,mode);
        page.ControlChanged+=UpdateIosNavigation;
        page.Notice+=text=>ShowActivity(text,1,5);
        page.AppleSupportRequested+=PrepareAppleSupport;
        page.VideoSize+=(width,height)=>{prefs.Aspect=(double)width/height;ApplyAspect();};
        return iosWorkspace=page;
    }

    void StartIos(ConnectionMode mode,bool startup) {
        try {
            var page=EnsureIosWorkspace();
            page.Begin(mode,!startup);
            iosSession=IosSession.Start(Path.Combine(root,"components","ios","Enclave.iOS.Engine.exe"),
                mode,prefs.DarkMode,page.Surface.Handle,Path.Combine(data,"iOS"));
            timer.Start();connectionHome.Finish();
            prefs.Platform=(int)PhonePlatform.Ios;prefs.IosConnection=(int)mode;SavePreferences();
            Append("IOS_LAUNCH TRANSPORT="+mode);
        } catch(Exception error) {
            StopMirror();connectionHome.ShowTransports(PhonePlatform.Ios);
            Append("IOS_LAUNCH_FAILED TYPE="+error.GetType().Name);
            ShowConnectionFailure(error is FileNotFoundException
                ?"本次安装未包含 iPhone 组件。\n请使用包含 iPhone 功能的飞地安装包。"
                :"iPhone 引擎未能启动。\n请重试或导出诊断。");
        }
    }

    void RestartAndroid() {
        if(awaitingChoice||connectionHome.Platform!=PhonePlatform.Android)return;
        BeginConnection(PhonePlatform.Android,(ConnectionMode)prefs.Connection,false,true);
    }

    long iosConnectTick;
    bool iosFirstFrame;
    async void BeginConnection(PhonePlatform platform,ConnectionMode mode,bool startup,bool reconnect=false) {
        if(connectionWork!=null||closing)return;
#if ENCLAVE_PUBLIC
        if(platform==PhonePlatform.Ios) {
            string ios=Path.Combine(root,"components","ios");
            if(File.Exists(Path.Combine(ios,"import-pre4.txt")) && !IosRuntimeImport.Ready(ios)) {
                if(connectionHome.Platform!=platform)connectionHome.ShowTransports(platform);
                if(startup||!IosRuntimeImport.Prompt(this,ios)||closing||IsDisposed)return;
            }
        }
#endif
        if(platform==PhonePlatform.Ios){iosConnectTick=System.Diagnostics.Stopwatch.GetTimestamp();iosFirstFrame=false;}
        StopMirror();
        awaitingChoice=false;lastFailure=lastCoreError="";
        tips.SetToolTip(back,"返回");
        if(connectionHome.Platform!=platform)connectionHome.ShowTransports(platform);
        bool pair=platform==PhonePlatform.Android&&mode==ConnectionMode.Wireless&&!HasSavedWireless;
        if(!pair||!retiring.IsCompleted)connectionHome.BeginConnecting(mode);
        if(!retiring.IsCompleted) {
            int generation=connectionGeneration;
            using(var pending=new CancellationTokenSource()) {
                connectionWork=pending;
                try {
                    await Task.WhenAny(retiring,Task.Delay(8000,pending.Token));
                    if(closing||IsDisposed||generation!=connectionGeneration)return;
                    if(!retiring.IsCompleted) {
                        ShowConnectionFailure("上一条连接仍在关闭，请稍后重试。");
                        return;
                    }
                } finally {
                    if(connectionWork==pending)connectionWork=null;
                    pending.Cancel();
                }
            }
        }
        if(pair){awaitingChoice=true;status.Visible=false;connectionHome.ShowPairing();return;}
        if(platform==PhonePlatform.Ios){StartIos(mode,startup);return;}
        prefs.Platform=(int)platform;prefs.Connection=(int)mode;SavePreferences();
        Append("CONNECTION_CHOSEN TRANSPORT="+(mode==ConnectionMode.Wireless?"wireless":"usb"));
        if(mode==ConnectionMode.Wireless)ConnectWireless(!startup&&!reconnect,startup);else StartMirror();
    }

    void ReturnToHome() {
        awaitingChoice=true;StopMirror();status.Visible=false;connectionHome.ShowPlatforms();
        FlushLog();
    }

    void TrackExit(Task worker) {
        if(worker==null)return;
        var observed=ObserveExit(worker);
        if(!observed.IsCompleted)retiring=retiring.IsCompleted?observed:Task.WhenAll(retiring,observed);
    }

    async Task ObserveExit(Task worker) {
        try {await worker.ConfigureAwait(false);}
        catch(OperationCanceledException) {}
        catch(Exception error){Append("SESSION_CLEANUP TYPE="+error.GetType().Name);}
    }

    static void CloseScrcpy(Process process) {
        using(process) {
            if(process.WaitForExit(1500))return;
            // Only the scrcpy child launched by this window. Never stop the
            // shared ADB server or an Apple/driver service.
            try {if(!process.HasExited)process.Kill();}
            catch(System.ComponentModel.Win32Exception) { /* Keep the gate closed until the child really exits. */ }
            process.WaitForExit();
        }
    }

    void StopMirror() {
        stopping=true;timer.Stop();retryAt=DateTime.MaxValue;
        connectionGeneration++;sessionGeneration++;
        if(connectionWork!=null){connectionWork.Cancel();connectionWork=null;}
        TrackExit(wirelessWork);wirelessWork=null;
        if(iosWorkspace!=null)iosWorkspace.End();
        if(iosSession!=null){TrackExit(iosSession.CloseAsync());iosSession=null;}
        Process previous;
        lock(outputGate){previous=mirror;mirror=null;pendingAspect=0;}
        ResetDeviceState();SetNavigation(false);
        if(previous!=null) {
            if(child!=IntPtr.Zero)Native.PostMessage(child,0x10,IntPtr.Zero,IntPtr.Zero);
            TrackExit(Task.Run(()=>CloseScrcpy(previous)));
        }
        child=IntPtr.Zero;connected=false;status.Visible=true;stopping=false;
    }

    // Only called after the message loop has returned. Keep the parent alive
    // for normal child cleanup without delaying a click or freezing the form.
    internal void FinishRuntime(){retiring.Wait(2800);}
}
