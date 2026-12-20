using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class MirrorMouseMessage {
    public readonly int Message;
    public readonly IntPtr WParam,LParam;
    public MirrorMouseMessage(int message,IntPtr wParam,IntPtr lParam){Message=message;WParam=wParam;LParam=lParam;}
}

sealed class MirrorMouseRoute {
    const int Modifiers=4|8;
    int pressed,modifiers;
    Point position;
    public bool HasPressedButtons {get{return pressed!=0;}}
    internal bool PrimaryOnly {get{return pressed==1;}}
    public bool Completed {get;private set;}
    public Point Position {get{return position;}}
    internal static bool IsWheel(int message) {
        const int WmMouseWheel=0x20A;
        const int WmMouseHorizontalWheel=0x20E;
        return message==WmMouseWheel||message==WmMouseHorizontalWheel;
    }
    internal static bool IsForwardedMessage(int message){return message>=0x200&&message<=0x209||message>=0x20B&&message<=0x20D;}
    internal static bool IsDown(int message){return message==0x201||message==0x203||message==0x204||message==0x206||message==0x207||message==0x209||message==0x20B||message==0x20D;}
    internal static bool IsUp(int message){return message==0x202||message==0x205||message==0x208||message==0x20C;}
    internal static int Button(int message,IntPtr wParam){
        if(message>=0x201&&message<=0x203)return 1;
        if(message>=0x204&&message<=0x206)return 2;
        if(message>=0x207&&message<=0x209)return 16;
        if(message>=0x20B&&message<=0x20D)return ((wParam.ToInt64()>>16)&0xffff)==2?64:32;
        return 0;
    }
    internal static Point ClientPoint(IntPtr value){long packed=value.ToInt64();return new Point((short)(packed&0xffff),(short)((packed>>16)&0xffff));}
    internal static IntPtr Pack(Point point){return new IntPtr(unchecked((int)((point.X&0xffff)|((point.Y&0xffff)<<16))));}
    public List<MirrorMouseMessage> Process(int message,IntPtr wParam,IntPtr lParam) {
        Completed=false;var result=new List<MirrorMouseMessage>();
        if(!IsForwardedMessage(message))return result;
        int flags=(int)(wParam.ToInt64()&0xffff);modifiers=flags&Modifiers;
        position=ClientPoint(lParam);int button=Button(message,wParam);
        if(IsDown(message)) {
            // SDL's button handler uses its last motion position. Prime it at
            // the exact down point without inventing a phone hover gesture.
            result.Add(new MirrorMouseMessage(0x200,new IntPtr(flags&~button),lParam));
            // Some virtual input tools post the button message without updating
            // its state bit. SDL reads that bit instead of the message type.
            pressed|=button;
            result.Add(new MirrorMouseMessage(message,new IntPtr(wParam.ToInt64()|(long)(uint)button),lParam));
            return result;
        }
        if(IsUp(message)) {
            if((pressed&button)==0)return result;
            pressed&=~button;
            result.Add(new MirrorMouseMessage(message,new IntPtr(wParam.ToInt64()&~(long)button),lParam));
            Completed=pressed==0;
            return result;
        }
        if(message==0x200) {
            int missing=pressed&~flags;
            AddReleases(result,missing);
            result.Add(new MirrorMouseMessage(message,wParam,lParam));
        }
        return result;
    }
    public List<MirrorMouseMessage> Cancel(){Completed=false;var result=new List<MirrorMouseMessage>();AddReleases(result,pressed);return result;}
    void AddReleases(List<MirrorMouseMessage> result,int release) {
        foreach(int bit in new[]{1,2,16,32,64})if((release&bit)!=0) {
            pressed&=~bit;int message=bit==1?0x202:bit==2?0x205:bit==16?0x208:0x20C;
            int flags=pressed|modifiers;if(bit==32||bit==64)flags|=(bit==32?1:2)<<16;
            result.Add(new MirrorMouseMessage(message,new IntPtr(flags),Pack(position)));
        }
    }
}

// Native video stays visible but disabled. This parent owns input and file drops;
// only an explicit mouse whitelist crosses into the foreign SDL window.
class MirrorInputPanel : Panel {
    readonly MirrorMouseRoute route=new MirrorMouseRoute();
    IntPtr nativeTarget;
    bool interactionEnabled,fileDropEnabled,handlingCapture;
    int presses,releases,unavailable,queuedButtons,rejectedPosts,correctedButtons,ignoredWheels;
    Form owner;
    public event Action<Point> VideoClicked;
    public event Action GestureEnded;
    public event Action<string[]> FilesDropped;
    public event Action GestureCancelled;
    internal Func<Point,bool,Point> MapNativeDrop;
    internal bool PrimaryDrag {get{return route.PrimaryOnly&&Capture;}}
    public MirrorInputPanel(){AllowDrop=true;TabStop=false;Cursor=Cursors.Arrow;}
    public IntPtr NativeTarget {
        get{return nativeTarget;}
        set{if(value==nativeTarget)return;CancelGesture();nativeTarget=value;presses=releases=unavailable=queuedButtons=rejectedPosts=correctedButtons=ignoredWheels=0;}
    }
    public bool InteractionEnabled {
        get{return interactionEnabled;}
        set{if(value==interactionEnabled)return;if(!value)CancelGesture();interactionEnabled=value;}
    }
    public bool FileDropEnabled {get{return fileDropEnabled;}set{fileDropEnabled=value;}}
    public string MouseSummary {get{return "按下 "+presses+" / 松开 "+releases+" / 当时不可转发 "+unavailable+
        " / 已交给窗口队列的按键事件 "+queuedButtons+" / 排队失败 "+rejectedPosts+" / 修正鼠标状态 "+correctedButtons+" / 已忽略滚轮 "+ignoredWheels+" / 面板捕获 "+(IsHandleCreated&&Capture?"有":"无");}}
    protected override void OnParentChanged(EventArgs e){base.OnParentChanged(e);WatchOwner();}
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);WatchOwner();}
    void WatchOwner() {
        Form next=FindForm();if(next==owner)return;
        if(owner!=null)owner.Deactivate-=OwnerDeactivated;
        owner=next;if(owner!=null)owner.Deactivate+=OwnerDeactivated;
    }
    void OwnerDeactivated(object sender,EventArgs e){CancelGesture();}
    protected override void OnLostFocus(EventArgs e){CancelGesture();base.OnLostFocus(e);}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!handlingCapture&&!Capture)CancelGesture();}
    public void CancelGesture() {
        bool had=route.HasPressedButtons;
        if(GestureCancelled!=null)GestureCancelled();
        Send(route.Cancel());
        SetOwnedCapture(false);
        if(had&&GestureEnded!=null)GestureEnded();
    }
    protected virtual void SetOwnedCapture(bool desired) {
        if(!IsHandleCreated||IsDisposed)return;
        handlingCapture=true;
        try{if(desired){if(!Capture)Capture=true;}else if(Capture)Capture=false;}
        finally{handlingCapture=false;}
    }
    bool ValidTarget(){return nativeTarget!=IntPtr.Zero&&IsHandleCreated&&IsWindow(nativeTarget)&&GetParent(nativeTarget)==Handle;}
    void Send(List<MirrorMouseMessage> messages) {
        if(!ValidTarget())return;
        foreach(var message in messages) {
            bool queued=PostMessage(nativeTarget,message.Message,message.WParam,message.LParam);
            if(!queued)rejectedPosts++;
            else if(MirrorMouseRoute.IsDown(message.Message)||MirrorMouseRoute.IsUp(message.Message))queuedButtons++;
        }
    }
    protected override void WndProc(ref Message message) {
        if(MirrorMouseRoute.IsWheel(message.Msg)){
            ignoredWheels++;
            message.Result=IntPtr.Zero;
            return;
        }
        if(message.Msg==0x1F){CancelGesture();message.Result=IntPtr.Zero;return;}
        if(!MirrorMouseRoute.IsForwardedMessage(message.Msg)){base.WndProc(ref message);return;}
        bool down=MirrorMouseRoute.IsDown(message.Msg),up=MirrorMouseRoute.IsUp(message.Msg);
        if(down)presses++;if(up)releases++;
        if(!interactionEnabled||!ValidTarget()){if(down||up)unavailable++;message.Result=IntPtr.Zero;return;}
        int button=MirrorMouseRoute.Button(message.Msg,message.WParam);Point point=MirrorMouseRoute.ClientPoint(message.LParam);
        bool had=route.HasPressedButtons;
        if(route.PrimaryOnly&&MapNativeDrop!=null&&(message.Msg==0x200||message.Msg==0x202)&&!ClientRectangle.Contains(point)){
            var mapped=MapNativeDrop(point,message.Msg==0x202);
            if(mapped!=point){
                point=mapped;message.LParam=MirrorMouseRoute.Pack(point);
                if(message.Msg==0x202)Send(route.Process(0x200,new IntPtr(1),message.LParam));
            }
        }
        if(down)OnMouseDown(new MouseEventArgs(MouseButton(button),IsDouble(message.Msg)?2:1,point.X,point.Y,0));
        if(!interactionEnabled||!ValidTarget()){if(down||up)unavailable++;message.Result=IntPtr.Zero;return;}
        var messages=route.Process(message.Msg,message.WParam,message.LParam);
        if((down||up)&&messages.Count>0&&messages[messages.Count-1].WParam!=message.WParam)correctedButtons++;
        bool completed=route.Completed;Point completedAt=route.Position;Send(messages);SetOwnedCapture(route.HasPressedButtons);
        if(message.Msg==0x200)OnMouseMove(new MouseEventArgs(MouseButtonMask(message.WParam),0,point.X,point.Y,0));
        if(up)OnMouseUp(new MouseEventArgs(MouseButton(button),1,point.X,point.Y,0));
        if(had&&!route.HasPressedButtons){var ended=GestureEnded;if(ended!=null)ended();}
        if(completed){var clicked=VideoClicked;if(clicked!=null)clicked(completedAt);}
        message.Result=message.Msg>=0x20B&&message.Msg<=0x20D?new IntPtr(1):IntPtr.Zero;
    }
    static bool IsDouble(int message){return message==0x203||message==0x206||message==0x209||message==0x20D;}
    static MouseButtons MouseButton(int bit){return bit==1?MouseButtons.Left:bit==2?MouseButtons.Right:bit==16?MouseButtons.Middle:bit==32?MouseButtons.XButton1:bit==64?MouseButtons.XButton2:MouseButtons.None;}
    static MouseButtons MouseButtonMask(IntPtr value){MouseButtons buttons=MouseButtons.None;foreach(int bit in new[]{1,2,16,32,64})if((value.ToInt64()&bit)!=0)buttons|=MouseButton(bit);return buttons;}
    protected override void OnDragEnter(DragEventArgs e){base.OnDragEnter(e);e.Effect=AcceptsFiles(e)?DragDropEffects.Copy:DragDropEffects.None;}
    protected override void OnDragOver(DragEventArgs e){base.OnDragOver(e);e.Effect=AcceptsFiles(e)?DragDropEffects.Copy:DragDropEffects.None;}
    protected override void OnDragDrop(DragEventArgs e) {
        base.OnDragDrop(e);string[] paths=ReadFiles(e.Data);if(!fileDropEnabled||paths==null||(e.AllowedEffect&DragDropEffects.Copy)==0){e.Effect=DragDropEffects.None;return;}
        e.Effect=DragDropEffects.Copy;var dropped=FilesDropped;if(dropped!=null)dropped(paths);
    }
    bool AcceptsFiles(DragEventArgs e){try{return fileDropEnabled&&(e.AllowedEffect&DragDropEffects.Copy)!=0&&e.Data!=null&&e.Data.GetDataPresent(DataFormats.FileDrop,false);}catch{return false;}}
    static string[] ReadFiles(IDataObject data) {
        try {
            if(data==null||!data.GetDataPresent(DataFormats.FileDrop,false))return null;
            var files=data.GetData(DataFormats.FileDrop,false) as string[];
            if(files==null||files.Length==0||files.Length>256)return null;
            foreach(string path in files)if(string.IsNullOrWhiteSpace(path))return null;
            return (string[])files.Clone();
        } catch{return null;}
    }
    protected override void Dispose(bool disposing){if(disposing){CancelGesture();if(owner!=null){owner.Deactivate-=OwnerDeactivated;owner=null;}}base.Dispose(disposing);}
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
}
