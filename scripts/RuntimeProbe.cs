using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Load the compiled product, not a test build. Only the two child executables
// in this disposable directory are substitutes. No network or phone is needed.
static class RuntimeProbe {
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static object Field(object o,string name){return o.GetType().GetField(name,Fields).GetValue(o);}
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window,int index,int value);
    static int Worker(bool ios,string mode) {
        string dir=Environment.GetEnvironmentVariable("ENCLAVE_PROBE_DIR");
        if(String.IsNullOrEmpty(dir))return 5;
        FileStream owned;
        try {owned=File.Open(Path.Combine(dir,"active"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);}
        catch(IOException){File.WriteAllText(Path.Combine(dir,"overlap"),"");return 6;}
        using(owned) {
            File.AppendAllText(Path.Combine(dir,"starts"),ios?"I":"A");
            if(ios) {
                Console.WriteLine("READY "+mode);
                while(Console.ReadLine()!=null){}
                Thread.Sleep(480);
                Console.WriteLine("STREAM 100 410");
            } else if(File.Exists(Path.Combine(dir,"deny"))) {
                Console.Error.WriteLine("ERROR: Device is unauthorized");
                return 1;
            } else {
                // Simulates scrcpy still starting: no HWND available for WM_CLOSE yet.
                Thread.Sleep(650);
                Console.WriteLine("INFO: Texture: 100x410");
            }
        }
        return 0;
    }
    static void Pump(int ms) {
        var watch=Stopwatch.StartNew();
        do { Application.DoEvents();Thread.Sleep(5); }while(watch.ElapsedMilliseconds<ms);
    }
    static void Until(Func<bool> done,string message) {
        var timer=Stopwatch.StartNew();
        while(!done()){Pump(10);Check(timer.ElapsedMilliseconds<20000,message);}
    }
    static ToolStripItem ReturnCommand(Form window) {
        window.GetType().GetMethod("BuildMenu",Fields).Invoke(window,null);
        var menu=(ContextMenuStrip)Field(window,"menu");
        foreach(ToolStripItem item in menu.Items)if(item.Text=="返回主页"){
            Check(item.Enabled,"Return command disabled");return item;
        }
        throw new Exception("Return command missing");
    }
    static string Starts(){
        try{return File.ReadAllText(Path.Combine(Root,"starts"));}catch(IOException){return "";}
    }
    static void Select(object page,bool ios,bool wireless=false) {
        ((Button)Field(page,ios?"Wireless":"Wired")).PerformClick();
        ((Button)Field(page,wireless?"Wireless":"Wired")).PerformClick();
    }
    static void Switch(Form host,string test) {
        object page=Field(host,"connectionHome");
        bool ios=test!="android";
        Select(page,ios,ios);
        Until(()=>Starts().Length==1,"Initial engine missing");
        var command=ReturnCommand(host);
        var sw=Stopwatch.StartNew();command.PerformClick();
        long menuMs=sw.ElapsedMilliseconds;
        Select(page,!ios);
        long ui=sw.ElapsedMilliseconds;
        Console.WriteLine("ReturnMs={0} BothClicksMs={1}",menuMs,ui);
        Check(ui<350,"UI blocked on old process exit");
        if(test=="cancel"){
            Pump(220);
            var cancel=(Button)Field(page,"cancel");
            Check(cancel.Visible&&cancel.Enabled,"No cancellation during shutdown");
            cancel.PerformClick();
            Pump(650);
            Check(Starts()=="I"&&(bool)Field(host,"awaitingChoice"),"Cancelled selection restarted");
            Select(page,true);
        }
        Until(()=>Starts().Length>=2||File.Exists(Path.Combine(Root,"overlap"))||((bool)Field(host,"awaitingChoice")),"New choice lost during exit");
        Check(!File.Exists(Path.Combine(Root,"overlap")),"Both engines active");
        Check(Starts()==(test=="cancel"?"II":ios?"IA":"AI"),"Engine order mismatch");
        Check((double)Field(Field(host,"prefs"),"Aspect")!=100d/410,"Retired session resized the new session");
        ReturnCommand(host).PerformClick();
        Pump(900);
        Check(Field(host,"mirror")==null&&Field(host,"iosSession")==null,"Engine left at home");
        Check(!((System.Windows.Forms.Timer)Field(host,"timer")).Enabled,"Connection heartbeat still running at home");
        Console.WriteLine("PASS {0} starts={1}",test,Starts());
    }
    static void RetryAfterFailure(Form host) {
        var page=Field(host,"connectionHome");
        File.WriteAllText(Path.Combine(Root,"deny"),"");
        Select(page,false);
        Until(()=>(bool)Field(host,"awaitingChoice")&&Field(host,"mirror")==null,"Failure did not restore the chooser");
        Check((bool)Field(host,"unauthorized"),"Exit raced the final Android error");
        Check(Field(host,"iosWorkspace")==null,"Android failure created the iPhone workspace");
        Check(!((System.Windows.Forms.Timer)Field(host,"timer")).Enabled,"Failed attempt kept polling");
        File.Delete(Path.Combine(Root,"deny"));
        ((Button)Field(page,"Wired")).PerformClick();
        Until(()=>Starts()=="AA","Retry ignored after failed startup");
        ReturnCommand(host).PerformClick();
        Console.WriteLine("PASS: Android error, idle chooser, manual retry");
    }
    static bool Running(string file) {
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))
            using(process)try {
                if(process.MainModule.FileName.StartsWith(Root,StringComparison.OrdinalIgnoreCase))return true;
            } catch(InvalidOperationException){}
        return false;
    }
    static void AndroidUsb(Form host,bool switchPlatforms) {
        var page=Field(host,"connectionHome");
        Field(host,"prefs").GetType().GetField("Audio").SetValue(Field(host,"prefs"),false);
        for(int pass=1;pass<=2;pass++) {
            var start=Stopwatch.StartNew();Select(page,false);
            Until(()=>(bool)Field(host,"connected"),"No Android USB surface");
            long ready=start.ElapsedMilliseconds;
            Pump(750);
            Check((bool)host.GetType().GetProperty("SessionTargetBound",Fields).GetValue(host,null),"Missing USB identity");
            Check(Running("scrcpy.exe")&&!Running("Enclave.iOS.Engine.exe")&&!Running("Enclave.iOS.AirPlay.exe")&&!Running("iUsbBridge.exe"),"Unexpected Android runtime set");
            using(var frontend=Process.GetCurrentProcess()) {
                var mirror=(Process)Field(host,"mirror");mirror.Refresh();
                Console.WriteLine("USB pass={0} surfaceMs={1} frontendPrivateKiB={2} scrcpyPrivateKiB={3}",
                    pass,ready,frontend.PrivateMemorySize64/1024,mirror.PrivateMemorySize64/1024);
            }
            var command=ReturnCommand(host);
            start.Restart();command.PerformClick();
            Console.WriteLine("USB returnMs={0}",start.ElapsedMilliseconds);
            if(!switchPlatforms)break;
            if(pass==1){
                Select(page,true);
                Until(()=>{
                    var session=Field(host,"iosSession");
                    return session!=null&&(bool)session.GetType().GetProperty("Ready").GetValue(session,null);
                },"iOS USB engine not ready");
                Pump(550);
                Check(Running("Enclave.iOS.Engine.exe")&&!Running("scrcpy.exe")&&!Running("adb.exe")&&!Running("Enclave.iOS.AirPlay.exe"),
                    "Android child or AirPlay left in iOS USB mode");
                ReturnCommand(host).PerformClick();
            }
        }
        Until(()=>!Running("scrcpy.exe")&&!Running("adb.exe")&&!Running("Enclave.iOS.Engine.exe"),"Session processes left at home");
        Console.WriteLine(switchPlatforms
            ?"PASS: physical Android USB, iOS USB engine only (no phone selected), physical Android USB, home."
            :"PASS: physical Android USB, home.");
    }
    [STAThread] static int Main(string[] args) {
        if(args[0]=="--enclave-host"||args[0]=="-d")return Worker(args[0]=="--enclave-host",args[1]);
        try {
            Environment.SetEnvironmentVariable("ENCLAVE_PROBE_DIR",Root);
            var start=Stopwatch.StartNew();
            SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Control.CheckForIllegalCrossThreadCalls=true;
            var type=Assembly.LoadFrom(args[0]).GetType("MainWindow",true);
            string data=Path.Combine(Root,"profile");
            bool automatic=args[1]=="auto";
            if(automatic){
                Directory.CreateDirectory(data);
                File.WriteAllText(Path.Combine(data,"settings.xml"),
                    "<Preferences><Platform>1</Platform><IosConnection>2</IosConnection><AutoConnectLast>true</AutoConnectLast></Preferences>");
            }
            using(var form=(Form)Activator.CreateInstance(type,new object[]{data})) {
                form.Opacity=0;form.ShowInTaskbar=false;
                SetWindowLong(form.Handle,-20,GetWindowLong(form.Handle,-20)|0x08000000);
                form.Shown+=(s,e)=>{((Form)Field(Field(form,"edgeChrome"),"edge")).Opacity=0;};
                Exception failure=null;
                form.Shown+=(s,e)=>form.BeginInvoke(new Action(()=>{
                    try {
                        long show=start.ElapsedMilliseconds;
                        Pump(350);
                        if(automatic){
                            Until(()=>Starts()=="I","Saved iPhone selection did not start");
                            Check(Field(form,"mirror")==null,"Automatic launch started the other platform");
                            ReturnCommand(form).PerformClick();
                            Pump(900);
                            Check(Starts()=="I"&&Field(form,"iosSession")==null,"Returning home auto-connected again");
                            Console.WriteLine("PASS: automatic iPhone startup and manual return");
                            return;
                        }
                        Check(Starts()==""&&Field(form,"iosSession")==null&&Field(form,"mirror")==null,"Unexpected startup engine");
                        if(args[1]=="idle") {
                            using(var p=Process.GetCurrentProcess()){
                                Console.WriteLine("ShowMs={0} PrivateKiB={1} WorkingKiB={2} Handles={3} Timer={4}",
                                    show,p.PrivateMemorySize64/1024,p.WorkingSet64/1024,p.HandleCount,
                                    ((System.Windows.Forms.Timer)Field(form,"timer")).Enabled);
                            }
                        } else if(args[1]=="retry")RetryAfterFailure(form);
                        else if(args[1]=="device"||args[1]=="usb")AndroidUsb(form,args[1]=="device");
                        else Switch(form,args[1]);
                    } catch(Exception ex){failure=ex;} finally {form.Close();}
                }));
                Application.Run(form);
                var drain=type.GetMethod("FinishRuntime",Fields);
                if(drain!=null)drain.Invoke(form,null);
                if(failure!=null)throw failure;
            }
            return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex.GetBaseException().Message);return 1;}
    }
}
