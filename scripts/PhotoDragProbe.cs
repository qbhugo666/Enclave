using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Exercise the built frontend with a disposable Android provider and desktop.
// The disabled child receives the simulated touch, not the phone or the user's mouse.
public static class PhotoDragProbe {
#if GRID_RUNNER
    [STAThread] static int Main(string[] args) {
        try{
            // Surface failures on CI instead of waiting on a WinForms error dialog.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            var app=Assembly.Load(File.ReadAllBytes(args[0]));
            object device=app.GetType("DeviceTarget").GetMethod("Serial").Invoke(null,new object[]{"GRID_TEST",false});
            Run(app,device,args[1],args[2]=="desktop");
            Console.WriteLine("Image fixture disposed: "+args[2]);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.GetBaseException());return 1;}
    }
#endif
    const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static object Read(object obj,string name){return obj.GetType().GetField(name,flags).GetValue(obj);}
    static void Set(object obj,string name,object value){obj.GetType().GetField(name,flags).SetValue(obj,value);}
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static void Dispatch(Control surface,int id,int buttons,Point pt) {
        var msg=Message.Create(surface.Handle,id,new IntPtr(buttons),new IntPtr((pt.X&65535)|(pt.Y<<16)));
        surface.GetType().GetMethod("WndProc",flags).Invoke(surface,new object[]{msg});
    }
    static void Pump(){
        // PowerShell has no WinForms Application.Run loop. Restore its test
        // dispatcher after DoEvents tears down the temporary message loop.
        var ui=SynchronizationContext.Current;
        Application.DoEvents();
        SynchronizationContext.SetSynchronizationContext(ui);
        Thread.Sleep(10);
    }
    sealed class Sink:Panel {
        public int Press,Release,Motion;
        protected override void WndProc(ref Message m){
            if(m.Msg==0x201||m.Msg==0x203){Press++;return;}
            if(m.Msg==0x202){Release++;return;}
            if(m.Msg==0x200){Motion++;return;}
            base.WndProc(ref m);
        }
    }
    // Win32 posts a hover to a newly capturing HWND without any down bit.
    // This probe dispatches its own buttons, so only discard that synthetic
    // cursor refresh on the disposable panel, never input to other windows.
    sealed class IgnoreHover : IMessageFilter,IDisposable {
        readonly IntPtr surface;
        public IgnoreHover(IntPtr surface){this.surface=surface;Application.AddMessageFilter(this);}
        public bool PreFilterMessage(ref Message m){return m.HWnd==surface&&m.Msg==0x200&&m.WParam==IntPtr.Zero;}
        public void Dispose(){Application.RemoveMessageFilter(this);}
    }
    static void Run(Assembly app,object device,string core,bool desktop) {
        Require(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA,"Use Windows PowerShell -STA");
        var idle=Stopwatch.StartNew();
        while(Control.MouseButtons!=MouseButtons.None||Control.ModifierKeys!=Keys.None){
            Require(idle.ElapsedMilliseconds<6500,"Input busy");Thread.Sleep(150);
        }
        var previous=SynchronizationContext.Current;
        using(var context=new WindowsFormsSynchronizationContext()){
            try{
                SynchronizationContext.SetSynchronizationContext(context);
                Drag(app.GetType("MainWindow"),device,core,core,desktop);
            }finally{SynchronizationContext.SetSynchronizationContext(previous);}
        }
    }
    static void Drag(Type type,object device,string core,string directory,bool desktop){
        using(var scope=new CancellationTokenSource(desktop?45000:25000))
        using(var host=(Form)Activator.CreateInstance(type,new object[]{Path.Combine(directory,"profile")}))
        using(var child=new Sink{Enabled=false,Dock=DockStyle.Fill}) {
            // Never activate the desktop or inject into another window.
            Require(host.Handle!=IntPtr.Zero,"No host handle");
            var video=(Control)Read(host,"video");
            var view=video.GetType();
            var handle=video.Handle;
            video.Controls.Add(child);
            Set(host,"core",core);Set(host,"activeTarget",device);
            Set(host,"awaitingChoice",false);Set(host,"connected",true);
            type.GetProperty("SessionTargetBound",flags).SetValue(host,true,null);
            Set(host,"interactionCancel",scope);
            view.GetProperty("NativeTarget",flags).SetValue(video,child.Handle,null);
            view.GetProperty("InteractionEnabled",flags).SetValue(video,true,null);
            Pump();Pump();
            var from=new Point(video.Width/2,video.Height/2);
            var to=new Point(video.Width+120,from.Y);
            var end=video.PointToScreen(to);
            int drops=0;
            Set(host,"photoDestination",new Func<Point,string>(p=>{
                if(p!=end)return null;
                drops++;
                return directory;
            }));
            Set(host,"photoInputActive",new Func<bool>(()=>!scope.IsCancellationRequested&&!video.InvokeRequired));
            using(new IgnoreHover(handle)){
                Require(core==directory&&(string)Read(device,"Selector")=="-s GRID_TEST","Synthetic devices only");
                if(desktop){
                    Require(File.Exists(Path.Combine(core,"fixture.png")),"Missing fixture");
                    Mobile(host,video,child,directory,from,to);
                    return;
                }
                // No source permission. Even on a repeated gallery press, forward
                // the native sequence immediately and do not query a page or tile.
                foreach(var dwell in new[]{10,480,300}){
                    child.Press=child.Release=child.Motion=0;
                    Dispatch(video,0x201,1,from);Pump();
                    Require(child.Press==1,"Phone DOWN was withheld for an image lookup");
                    Thread.Sleep(dwell);
                    Dispatch(video,0x200,1,to);
                    Dispatch(video,0x202,0,to);Pump();
                    Require(child.Release==1&&!video.Capture&&drops==0,"Swipe or long hold was stolen");
                    Require(!File.Exists(Path.Combine(core,"queried")),"A gesture caused a screen or file query");
                    Console.WriteLine("PASS: unclaimed press "+dwell+" ms, immediate DOWN/UP and no image lookup");
                }
            }
        }
    }
    static void ClickDropMenu(Form host){
        host.GetType().GetMethod("BuildMenu",flags).Invoke(host,null);
        var menu=(ContextMenuStrip)Read(host,"menu");
        foreach(ToolStripItem group in menu.Items){
            if(group.Text!="更多设置")continue;
            foreach(ToolStripItem option in ((ToolStripMenuItem)group).DropDownItems){
                if(option.Text!="从手机拖图")continue;
                Require(option.Enabled,"Native file drag disabled for a connected phone");
                option.PerformClick();return;
            }
        }
        throw new InvalidOperationException("File drag menu missing");
    }
    // Polling must not take away the stand-in ADB process's right to append.
    static StreamReader OpenRecord(string path){
        return new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite));
    }
    static string ReadRecord(string path){
        using(var reader=OpenRecord(path))return reader.ReadToEnd();
    }
    static void Mobile(Form host,Control video,Sink child,string dir,Point from,Point to){
        var type=host.GetType();
        Require(video.GetType().GetField("MapNativeDrop",flags)!=null,"Native file drag missing from this build");
        string hold=Path.Combine(dir,"hold"),release=Path.Combine(dir,"release");
        string record=Path.Combine(dir,"imageRequests");
        File.WriteAllText(record,"");
        using(var reader=OpenRecord(record)){
            File.AppendAllText(record,"N");
            Require(reader.ReadToEnd()=="N","Polling blocked or hid the fixture reply");
        }
        Console.WriteLine("PASS: fixture reply while the observer is reading");
        var outerScope=Read(host,"interactionCancel");
        foreach(string mode in new[]{"send","drag","cancel","inside","foreign","unsolicited","nolift","late"}){
            File.Delete(hold);File.Delete(release);
            string sink=Directory.CreateDirectory(Path.Combine(dir,"native"+mode)).FullName;
            File.WriteAllText(Path.Combine(dir,"mode"),mode);
            File.WriteAllText(record,"");
            string stage="initial";
            Set(host,"ImageDirectory",new Func<string>(()=>sink));
            Action<Func<bool>> until=ready=>{
                var watch=Stopwatch.StartNew();
                while(!ready()){
                    Pump();
                    if(watch.ElapsedMilliseconds>=5200)
                        throw new InvalidOperationException("Timeout during "+mode+"/"+stage+" requests="+ReadRecord(record)+
                            " edge="+Read(host,"edgeVisible")+" capture="+video.Capture+
                            " primary="+Read(video,"interactionEnabled")+" lift="+Read(host,"nativeLift")+
                            " connected="+Read(host,"imageConnected")+" asleep="+Read(host,"asleep")+
                            " stopping="+Read(host,"stopping")+" closing="+Read(host,"closing")+
                            " session="+(Read(host,"imageLink")!=null)+" desktop="+Directory.GetFiles(sink).Length);
                }
            };
            using(var cancel=new CancellationTokenSource()){
                Set(host,"interactionCancel",cancel);
                type.GetMethod("StartImages",flags).Invoke(host,null);
                Task listen=(Task)Read(host,"imageListener");
                try{
                    if(mode!="send"&&mode!="unsolicited"){
                        stage="connect";
                        if(mode!="drag")until(()=>(bool)Read(host,"imageConnected"));
                        ClickDropMenu(host);
                        stage="edge";
                        until(()=>(bool)Read(host,"edgeVisible"));
                        child.Press=child.Motion=child.Release=0;
                        Dispatch(video,0x201,1,from);Pump();
                        Require(child.Press==1,"Phone did not receive native DOWN");
                        File.WriteAllText(hold,"");
                        stage="lift";
                        if(mode!="nolift")until(()=>(bool)Read(host,"nativeLift"));
                        Point p=mode=="inside"?from:mode=="foreign"?new Point(to.X+5,to.Y):to;
                        Dispatch(video,0x200,1,p);
                        if(mode=="cancel")video.GetType().GetMethod("CancelGesture").Invoke(video,null);
                        Dispatch(video,0x202,0,p);Pump();
                        Require(child.Release==1,"Unbalanced native release");
                        if(mode=="late"){
                            var watch=(Stopwatch)Read(host,"released");
                            Require(watch.IsRunning,"Missing desktop release timestamp");
                            var delay=Stopwatch.StartNew();
                            while(delay.ElapsedMilliseconds<=3010)Pump();
                        }
                        File.WriteAllText(release,"");
                    }
                    bool allowed=mode=="send"||mode=="drag";
                    stage="reply";
                    until(()=>ReadRecord(record).EndsWith(allowed?"A":"N"));
                    Require(ReadRecord(record)==(allowed?"TA":"N"),"Wrong native handoff");
                    var files=Directory.GetFiles(sink);
                    Require(files.Length==(allowed?1:0),"Unexpected saved count");
                    if(allowed)Require(Convert.ToBase64String(File.ReadAllBytes(files[0]))==
                        Convert.ToBase64String(File.ReadAllBytes(Path.Combine(dir,"fixture.png"))),"Bytes changed");
                    Console.WriteLine("PASS: native image "+mode+" accepted files="+files.Length);
                }finally{
                    // Only the inner image fixture is ending. A subsequent Deactivate
                    // must not see a token source already released by the fixture.
                    Set(host,"interactionCancel",outerScope);
                    type.GetMethod("StopImages",flags).Invoke(host,null);
                    cancel.Cancel();
                    stage="teardown";
                    until(()=>listen.IsCompleted);
                    var work=(Task)Read(host,"photoWork");
                    if(work!=null)until(()=>work.IsCompleted);
                    Console.WriteLine("Image listener stopped: "+mode);
                }
            }
        }
        // Windows can deliver the same event during host disposal on a CI desktop.
        type.GetMethod("OnDeactivate",flags).Invoke(host,new object[]{EventArgs.Empty});
        Require(ReferenceEquals(Read(host,"interactionCancel"),outerScope),"Image fixture leaked its session");
        Console.WriteLine("PASS: deactivation after image fixture shutdown");
    }
}
