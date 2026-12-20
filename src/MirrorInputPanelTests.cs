using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class MirrorInputPanelTests {
    sealed class DropProbe : MirrorInputPanel {
        public bool CaptureRequested;
        protected override void SetOwnedCapture(bool desired){CaptureRequested=desired;}
        public void Dispatch(int message,IntPtr w,IntPtr l){var native=Message.Create(Handle,message,w,l);base.WndProc(ref native);}
        public void LoseCapture(){base.OnMouseCaptureChanged(EventArgs.Empty);}
        public DragDropEffects DragEnterData(IDataObject data,DragDropEffects allowed){var e=new DragEventArgs(data,0,0,0,allowed,DragDropEffects.None);base.OnDragEnter(e);return e.Effect;}
        public DragDropEffects Drop(IDataObject data,DragDropEffects allowed){var e=new DragEventArgs(data,0,0,0,allowed,DragDropEffects.None);base.OnDragDrop(e);return e.Effect;}
    }
    sealed class QuietHost : Form {
        public QuietHost(){AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-20000,-20000);ClientSize=new Size(180,240);}
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
    }
    delegate IntPtr WindowProc(IntPtr window,uint message,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct WindowClass {
        public uint style;public WindowProc procedure;public int classExtra,windowExtra;public IntPtr instance,icon,cursor,background;public string menu,name;
    }
    [StructLayout(LayoutKind.Sequential)] struct NativePoint {public int X,Y;public NativePoint(int x,int y){X=x;Y=y;}}
    [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int Left,Top,Right,Bottom;}
    static readonly WindowProc procedure=PaintAndRecord;
    static readonly List<MirrorMouseMessage> nativeEvents=new List<MirrorMouseMessage>();
    public static void Run() {
        PureRouting();DisabledSurfaceAndDrop();
        Console.WriteLine("PASS: logical mouse routing/capture intent, owned-state cancellation, disabled visible native surface and copy-only file drops.");
    }
    static void PureRouting() {
        var route=new MirrorMouseRoute();IntPtr point=MirrorMouseRoute.Pack(new Point(22,34));
        var sent=route.Process(0x201,new IntPtr(1|8),point);
        Assert(sent.Count==2&&sent[0].Message==0x200&&sent[0].WParam==new IntPtr(8)&&sent[1].Message==0x201&&sent[1].WParam==new IntPtr(9)&&sent[1].LParam==point&&route.HasPressedButtons,"Logical primary down was altered or its SDL position was not primed");
        route.Process(0x204,new IntPtr(3|8),point);route.Process(0x202,new IntPtr(2|8),point);
        Assert(route.HasPressedButtons&&!route.Completed,"First release ended a multi-button gesture");
        sent=route.Process(0x205,new IntPtr(8),point);Assert(sent.Count==1&&route.Completed&&!route.HasPressedButtons,"Final release did not complete capture intent");
        sent=route.Cancel();Assert(sent.Count==0,"Unowned physical buttons were released");
        route.Process(0x201,new IntPtr(1),point);route.Process(0x20B,new IntPtr((2<<16)|65),point);sent=route.Cancel();
        Assert(sent.Count==2&&sent[0].Message==0x202&&sent[1].Message==0x20C&&sent[1].WParam==new IntPtr(2<<16)&&!route.HasPressedButtons,"Cancel did not release exactly this router's left/X2 downs");
        route.Process(0x207,new IntPtr(16),point);sent=route.Process(0x200,IntPtr.Zero,MirrorMouseRoute.Pack(new Point(-5,270)));
        Assert(sent.Count==2&&sent[0].Message==0x208&&sent[1].Message==0x200&&!route.HasPressedButtons&&!route.Completed,"Missing owned UP did not normalize without inventing a click");
        foreach(int message in new[]{0x233,0x100,0x101,0x102,0x10F})Assert(route.Process(message,IntPtr.Zero,IntPtr.Zero).Count==0,"Drop/keyboard message entered native mouse route");
        foreach(int message in new[]{0x203,0x206,0x209,0x20D}){sent=route.Process(message,new IntPtr(message==0x20D?(1<<16)|32:message==0x203?1:message==0x206?2:16),point);Assert(sent[sent.Count-1].Message==message,"Double click message was rewritten");route.Cancel();}
        Assert(MirrorMouseRoute.ClientPoint(MirrorMouseRoute.Pack(new Point(-32000,32760)))==new Point(-32000,32760),"Signed captured coordinates were damaged");
    }
    static void DisabledSurfaceAndDrop() {
        string className="Enclave.NativeInputTest."+Guid.NewGuid().ToString("N");var definition=new WindowClass {procedure=procedure,name=className,instance=GetModuleHandle(null)};
        Assert(RegisterClass(ref definition)!=0,"Could not register native surface test class");IntPtr child=IntPtr.Zero;
        try {using(var host=new QuietHost())using(var panel=new DropProbe {Dock=DockStyle.Fill}) {
            host.Controls.Add(panel);host.Show();Application.DoEvents();
            child=CreateWindowEx(0,className,"test surface",unchecked((int)0x58000000),0,0,panel.ClientSize.Width,panel.ClientSize.Height,panel.Handle,IntPtr.Zero,definition.instance,IntPtr.Zero);
            Assert(child!=IntPtr.Zero&&IsWindowVisible(child)&&!IsWindowEnabled(child),"Native video did not remain visible while disabled");
            Assert(ChildWindowFromPointEx(panel.Handle,new NativePoint(24,24),2)==panel.Handle,"Disabled native surface still owns parent hit testing");
            Assert(ChildWindowFromPointEx(panel.Handle,new NativePoint(24,24),0)==child,"Native test surface does not cover the parent");
            using(var bitmap=new Bitmap(panel.Width,panel.Height))using(var graphics=Graphics.FromImage(bitmap)) {
                graphics.Clear(Color.Black);IntPtr hdc=graphics.GetHdc();try{SendMessage(child,0x318,hdc,new IntPtr(4));}finally{graphics.ReleaseHdc(hdc);}
                Assert(bitmap.GetPixel(24,24).ToArgb()==Color.White.ToArgb(),"Disabled native surface stopped painting video pixels");
            }
            panel.NativeTarget=child;nativeEvents.Clear();
            var route=new MirrorMouseRoute();IntPtr point=MirrorMouseRoute.Pack(new Point(24,24));
            var events=route.Process(0x201,new IntPtr(1),point);events.AddRange(route.Process(0x202,IntPtr.Zero,point));
            foreach(var message in events)Assert(PostMessage(child,(uint)message.Message,message.WParam,message.LParam),"Posted mouse message was rejected");
            Application.DoEvents();Assert(nativeEvents.Count==3&&nativeEvents[1].Message==0x201&&nativeEvents[2].Message==0x202,"Disabled native target did not receive explicit mouse messages");
            PanelLifecycle(panel,child);
            NativeDrag(panel);
            nativeEvents.Clear();foreach(var message in events)PostMessage(child,(uint)message.Message,message.WParam,message.LParam);Application.DoEvents();
            int drops=0;string[] received=null;panel.FilesDropped+=files=>{drops++;received=files;};
            var data=new DataObject();string[] original={@"C:\synthetic\photo.png",@"C:\synthetic\package.apk"};data.SetData(DataFormats.FileDrop,original);
            Assert(panel.DragEnterData(data,DragDropEffects.Copy)==DragDropEffects.None,"Disconnected panel accepted files");
            panel.FileDropEnabled=true;panel.InteractionEnabled=false;
            Assert(panel.DragEnterData(data,DragDropEffects.Copy)==DragDropEffects.Copy&&panel.Drop(data,DragDropEffects.Copy)==DragDropEffects.Copy&&drops==1&&received.Length==2,"Sleeping panel cannot route files to its own transfer event");
            received[0]="changed";Assert(original[0]!=received[0],"File drop shared a mutable producer array");
            Assert(panel.Drop(data,DragDropEffects.Move)==DragDropEffects.None&&drops==1,"File drop may move user originals");
            Assert(panel.Drop(new DataObject(DataFormats.Text,"not a file"),DragDropEffects.Copy)==DragDropEffects.None&&drops==1&&nativeEvents.Count==3,"Non-file data/native drop bypassed the own event");
            panel.NativeTarget=IntPtr.Zero;DestroyWindow(child);child=IntPtr.Zero;host.Close();
        }}finally{if(child!=IntPtr.Zero)DestroyWindow(child);UnregisterClass(className,definition.instance);}
    }
    static void NativeDrag(DropProbe panel){
        panel.InteractionEnabled=true;
        var start=MirrorMouseRoute.Pack(new Point(41,72));
        var inside=MirrorMouseRoute.Pack(new Point(45,74));
        var outside=MirrorMouseRoute.Pack(new Point(panel.Width+74,72));
        var target=new Point(panel.Width-10,panel.Height/2);
        int release=0;
        panel.MapNativeDrop=(p,up)=>{if(up)release++;return target;};
        try{
            nativeEvents.Clear();
            panel.Dispatch(0x201,new IntPtr(1),start);
            panel.Dispatch(0x200,new IntPtr(1),inside);
            panel.Dispatch(0x200,new IntPtr(1),outside);
            panel.Dispatch(0x202,IntPtr.Zero,outside);
            Application.DoEvents();
            Assert(release==1&&nativeEvents.Count==6&&nativeEvents[1].LParam==start&&nativeEvents[2].LParam==inside&&
                nativeEvents[4].Message==0x200&&nativeEvents[5].Message==0x202&&
                nativeEvents[4].LParam==MirrorMouseRoute.Pack(target)&&nativeEvents[5].LParam==nativeEvents[4].LParam,
                "The mobile target did not receive exactly one positioned release");
            panel.Dispatch(0x201,new IntPtr(1),start);
            panel.Dispatch(0x200,new IntPtr(1),outside);
            panel.LoseCapture();
            panel.Dispatch(0x202,IntPtr.Zero,outside);
            panel.Dispatch(0x201,new IntPtr(1),start);
            panel.Dispatch(0x202,IntPtr.Zero,inside);
            Application.DoEvents();
            Assert(release==1,"Capture loss or in-app release committed a phone drag");
        }finally{panel.MapNativeDrop=null;panel.InteractionEnabled=false;}
    }
    static void PanelLifecycle(DropProbe panel,IntPtr child) {
        int ended=0,clicked=0;Point release=Point.Empty;
        MouseEventHandler before=(s,e)=>PostMessage(child,0x100,new IntPtr(17),IntPtr.Zero);
        Action finish=()=>{ended++;PostMessage(child,0x101,new IntPtr(17),IntPtr.Zero);};
        Action<Point> click=p=>{clicked++;release=p;};
        panel.MouseDown+=before;panel.GestureEnded+=finish;panel.VideoClicked+=click;panel.InteractionEnabled=true;
        try {
            nativeEvents.Clear();IntPtr point=MirrorMouseRoute.Pack(new Point(32,45));
            panel.Dispatch(0x201,new IntPtr(1|8),point);Assert(panel.CaptureRequested,"Panel did not request capture after its down");
            panel.Dispatch(0x202,new IntPtr(8),point);Application.DoEvents();
            Assert(!panel.CaptureRequested&&clicked==1&&ended==1&&release==new Point(32,45),"Panel did not release capture/report the final click");
            Assert(nativeEvents.Count==5&&nativeEvents[0].Message==0x100&&nativeEvents[1].Message==0x200&&nativeEvents[2].Message==0x201&&nativeEvents[3].Message==0x202&&nativeEvents[4].Message==0x101,"Modifier hooks are not ordered before native down/after native up");
            Assert(panel.MouseSummary.Contains("按下 1 / 松开 1 / 当时不可转发 0 / 已交给窗口队列的按键事件 2"),"Diagnostic counters missed the real window dispatch");
            nativeEvents.Clear();panel.Dispatch(0x201,new IntPtr(1),point);panel.LoseCapture();Application.DoEvents();
            Assert(!panel.CaptureRequested&&clicked==1&&ended==2&&nativeEvents.Exists(value=>value.Message==0x202),"Lost capture did not finish only its own down without inventing a click");
            nativeEvents.Clear();panel.CancelGesture();Application.DoEvents();Assert(nativeEvents.Count==0&&ended==2,"Repeated cancellation emitted unrelated releases");
            panel.Dispatch(0x204,new IntPtr(2),point);panel.InteractionEnabled=false;Application.DoEvents();
            Assert(!panel.CaptureRequested&&ended==3&&nativeEvents.Exists(value=>value.Message==0x205),"Disabling interaction did not release the panel's gesture");
            nativeEvents.Clear();panel.Dispatch(0x201,new IntPtr(1),point);Application.DoEvents();Assert(nativeEvents.Count==0&&!panel.CaptureRequested,"Disabled interaction still forwarded a click");
            Assert(panel.MouseSummary.Contains("当时不可转发 1"),"A blocked press was counted as a forwarded click");
            panel.InteractionEnabled=true;panel.Dispatch(0x201,new IntPtr(1),point);panel.NativeTarget=IntPtr.Zero;Application.DoEvents();
            Assert(!panel.CaptureRequested&&ended==4&&nativeEvents.Exists(value=>value.Message==0x202),"Changing target left a button down in the previous target");
            panel.NativeTarget=child;
            Assert(panel.MouseSummary.Contains("按下 0 / 松开 0 / 当时不可转发 0"),"Old mouse diagnostics survived a target change");
            nativeEvents.Clear();
            panel.Dispatch(0x201,new IntPtr(8),point);
            panel.Dispatch(0x202,new IntPtr(9),point);
            Application.DoEvents();
            var down=nativeEvents.Find(value=>value.Message==0x201);
            var up=nativeEvents.Find(value=>value.Message==0x202);
            Assert(down!=null&&up!=null&&down.WParam.ToInt64()==9&&up.WParam.ToInt64()==8,
                "Synthetic primary button transitions carry inconsistent SDL button flags");
            Assert(panel.MouseSummary.Contains("修正鼠标状态 2"),"Diagnostic counters missed repaired mouse state flags");
            nativeEvents.Clear();
            int priorClicks=clicked;
            int priorEnds=ended;
            var wheel=new IntPtr(unchecked((int)0xFF880000));
            var screen=MirrorMouseRoute.Pack(new Point(-300,1200));
            foreach(int message in new[]{0x20A,0x20E})panel.Dispatch(message,wheel,screen);
            Application.DoEvents();
            Assert(nativeEvents.Count==0&&!panel.CaptureRequested&&clicked==priorClicks&&ended==priorEnds,
                "Rotating the wheel reached the Android engine or started a gesture");
            panel.Dispatch(0x201,new IntPtr(1),point);
            Application.DoEvents();
            nativeEvents.Clear();
            foreach(int message in new[]{0x20A,0x20E})panel.Dispatch(message,wheel,screen);
            Application.DoEvents();
            Assert(nativeEvents.Count==0&&panel.CaptureRequested&&clicked==priorClicks&&ended==priorEnds,
                "Rotating the wheel altered the active Android drag");
            panel.Dispatch(0x200,new IntPtr(1),MirrorMouseRoute.Pack(new Point(32,70)));
            panel.Dispatch(0x202,IntPtr.Zero,point);
            Application.DoEvents();
            Assert(nativeEvents.Count==3&&nativeEvents[0].Message==0x200&&nativeEvents[1].Message==0x202
                &&nativeEvents[2].Message==0x101&&!panel.CaptureRequested&&clicked==priorClicks+1&&ended==priorEnds+1,
                "Android drag did not move and release normally after ignored wheel input");
        } finally {panel.InteractionEnabled=false;panel.MouseDown-=before;panel.GestureEnded-=finish;panel.VideoClicked-=click;}
    }
    static IntPtr PaintAndRecord(IntPtr window,uint message,IntPtr w,IntPtr l) {
        if(message==0x318){NativeRect rect;GetClientRect(window,out rect);FillRect(w,ref rect,GetStockObject(0));return IntPtr.Zero;}
        if(MirrorMouseRoute.IsForwardedMessage((int)message)||message==0x20A||message==0x20E||message==0x233||message==0x100||message==0x101){nativeEvents.Add(new MirrorMouseMessage((int)message,w,l));return IntPtr.Zero;}
        return DefWindowProc(window,message,w,l);
    }
    static void Assert(bool value,string message){if(!value)throw new Exception(message);}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern ushort RegisterClass(ref WindowClass definition);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool UnregisterClass(string name,IntPtr instance);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(int extended,string name,string title,int style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr parent,NativePoint point,uint flags);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out NativeRect rectangle);
    [DllImport("user32.dll")] static extern int FillRect(IntPtr dc,ref NativeRect rectangle,IntPtr brush);
    [DllImport("gdi32.dll")] static extern IntPtr GetStockObject(int objectId);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr window,uint message,IntPtr w,IntPtr l);
}
