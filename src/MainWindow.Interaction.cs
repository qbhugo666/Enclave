using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class MainWindow {
    readonly WindowsImeInput computerInput=new WindowsImeInput();
    readonly InteractionNotice activity=new InteractionNotice {Visible=false,TextAlign=ContentAlignment.MiddleCenter,AutoSize=false,AccessibleName="传输与输入状态"};
    readonly Queue<Func<Task>> phoneActions=new Queue<Func<Task>>();
    readonly Queue<string> fileQueue=new Queue<string>();
    CancellationTokenSource interactionCancel;
    CancellationTokenSource keyboardCancel;
    TaskCompletionSource<string> pendingPhoneCopy;
    ScrcpyControlSession phoneControl;
    Task transfers=Task.FromResult(0);
    Task activeTransferIo;
    bool drainingInput,transferBusy,controlReady;
    int interactionGeneration,activityPriority;
    int keyboardEpoch,pendingKeyboardActions;
    DateTime activityUntil=DateTime.MinValue;
    bool gestureControl,gestureShift;

    void InitializeInteractions() {
        photoInputActive=CanUsePhoneInput;
        video.MapNativeDrop=MapNativeDrop;
        video.GestureCancelled+=EndLift;
        computerInput.Enabled=false;computerInput.Font=Theme.Body;Controls.Add(computerInput);computerInput.SendToBack();
        computerInput.CommittedText+=SubmitComputerText;computerInput.ControlKey+=SubmitComputerKey;
        computerInput.LostFocus+=(s,e)=>ResetKeyboardScope(true);
        Controls.Add(activity);activity.BringToFront();
        AllowDrop=true;DragEnter+=FileDragEnter;DragOver+=FileDragEnter;DragLeave+=(s,e)=>EndDropHint();DragDrop+=FileDrop;
        activity.AllowDrop=true;activity.DragEnter+=FileDragEnter;activity.DragOver+=FileDragEnter;activity.DragDrop+=FileDrop;
        video.FilesDropped+=QueueFiles;
        video.DragEnter+=FileDragEnter;
        video.DragLeave+=(s,e)=>EndDropHint();
        video.MouseDown+=(s,e)=>{
            if(!CanUsePhoneInput())return;
            ResetKeyboardScope(true);
            computerInput.CancelComposition();computerInput.SetCandidateAnchor(e.Location);
            if(!gestureControl&&(ModifierKeys&Keys.Control)!=0){gestureControl=true;Native.PostMessage(child,0x100,new IntPtr(0x11),new IntPtr(0x001D0001));}
            if(!gestureShift&&(ModifierKeys&Keys.Shift)!=0){gestureShift=true;Native.PostMessage(child,0x100,new IntPtr(0x10),new IntPtr(0x002A0001));}
        };
        video.GestureEnded+=()=>{
            IntPtr target=video.NativeTarget;if(target!=IntPtr.Zero){if(gestureControl)Native.PostMessage(target,0x101,new IntPtr(0x11),new IntPtr(unchecked((int)0xC01D0001)));if(gestureShift)Native.PostMessage(target,0x101,new IntPtr(0x10),new IntPtr(unchecked((int)0xC02A0001)));}
            gestureControl=gestureShift=false;
        };
        video.VideoClicked+=point=>{computerInput.SetCandidateAnchor(point);FocusPhoneInput();PrepareComputerInput();};
        Activated+=(s,e)=>{if(connected)BeginInvoke(new Action(FocusPhoneInput));};
        Deactivate+=(s,e)=>ResetKeyboardScope(true);
    }
    ClipboardSync clipboardSync;
    ClipboardListener clipboardListener;
    void StartClipboardSync() {
        StopClipboardSync();
        if(!prefs.SyncClipboard||!SessionTargetBound||interactionCancel==null||closing)return;
        var control=new ScrcpyControlSession(Path.Combine(core,"adb.exe"),Path.Combine(core,"scrcpy-server"),activeTarget,Append,true);
        try {
            clipboardSync=new ClipboardSync(control,action=>{if(!IsDisposed&&IsHandleCreated)try{BeginInvoke(action);}catch(InvalidOperationException){}},ClipboardListener.Sequence,ClipboardListener.Read,text=>Clipboard.SetText(text,TextDataFormat.UnicodeText),text=>{Append("CLIPBOARD_SYNC=retry_or_skip");ShowActivity(text,3);});
            clipboardListener=new ClipboardListener(()=>{if(clipboardSync!=null)clipboardSync.LocalChanged();});
            clipboardSync.Tick();Append("CLIPBOARD_SYNC=enabled");
        }catch{StopClipboardSync();control.Dispose();ShowActivity("剪贴板同步未能开启，请重试",3);}
    }
    void StopClipboardSync() {
        var listener=clipboardListener;clipboardListener=null;if(listener!=null)listener.Dispose();
        var sync=clipboardSync;clipboardSync=null;if(sync!=null)TrackExit(sync.CloseAsync());
    }
    Task PastePhoneText(ScrcpyControlSession control,string text,CancellationToken token){return clipboardSync!=null?clipboardSync.PasteTextAsync(text,token):control.PasteTextAsync(text,token);}
    void ToggleClipboardSync(){prefs.SyncClipboard=!prefs.SyncClipboard;SavePreferences();if(prefs.SyncClipboard)StartClipboardSync();else StopClipboardSync();}
    void BeginInteractionSession() {
        StopInteractionSession();interactionCancel=new CancellationTokenSource();
        ResetKeyboardScope(false);
        if(SessionTargetBound)phoneControl=new ScrcpyControlSession(Path.Combine(core,"adb.exe"),Path.Combine(core,"scrcpy-server"),activeTarget,Append);
        computerInput.Enabled=SessionTargetBound;video.NativeTarget=child;video.FileDropEnabled=SessionTargetBound;video.InteractionEnabled=!asleep;
        EnableWindow(child,false);FocusPhoneInput();StartClipboardSync();
        StartImages();
    }
    void StopInteractionSession() {
        StopImages();
        StopClipboardSync();
        computerInput.Enabled=false;computerInput.CancelComposition();
        video.InteractionEnabled=false;video.FileDropEnabled=false;video.NativeTarget=IntPtr.Zero;
        interactionGeneration++;phoneActions.Clear();fileQueue.Clear();controlReady=false;
        keyboardEpoch++;pendingKeyboardActions=0;if(pendingPhoneCopy!=null)pendingPhoneCopy.TrySetCanceled();pendingPhoneCopy=null;var oldKeyboard=keyboardCancel;keyboardCancel=null;if(oldKeyboard!=null)oldKeyboard.Cancel();
        var cancellation=interactionCancel;interactionCancel=null;if(cancellation!=null)cancellation.Cancel();
        TrackExit(activeTransferIo);
        var control=phoneControl;phoneControl=null;if(control!=null)TrackExit(control.CloseAsync());
        activity.Visible=false;activityUntil=DateTime.MinValue;
    }
    void LayoutInteractions(Rectangle viewport) {
        computerInput.Bounds=viewport;computerInput.SendToBack();
        int width=Math.Min(Math.Max(1,viewport.Width-UiMetrics.Px(32)),UiMetrics.Px(310)),height=UiMetrics.Px(38);
        activity.SetBounds(viewport.Left+(viewport.Width-width)/2,Math.Max(viewport.Top,viewport.Bottom-UiMetrics.Px(82)),width,height);
        var old=activity.Region;activity.Region=PhoneCorners.RegionFor(activity.Size,null);if(old!=null)old.Dispose();activity.BringToFront();
    }
    bool CanUsePhoneInput(){return SessionTargetBound&&connected&&!closing&&!stopping&&!asleep&&!awaitingChoice&&(menu==null||!menu.Visible)&&GetForegroundWindow()==Handle;}
    void FocusPhoneInput(){if(CanUsePhoneInput()&&computerInput.Enabled)computerInput.Focus();}
    void InteractionTick() {
        if(nativeLift&&released.IsRunning&&released.ElapsedMilliseconds>3000)EndLift();
        if(clipboardSync!=null)clipboardSync.Tick();
        if(connected&&SessionTargetBound&&phoneControl==null&&!closing&&!stopping)BeginInteractionSession();
        video.InteractionEnabled=connected&&!closing&&!stopping&&!asleep&&!awaitingChoice&&(menu==null||!menu.Visible);video.FileDropEnabled=SessionTargetBound&&connected&&!closing&&!awaitingChoice;
        if(activity.Visible&&DateTime.UtcNow>=activityUntil){activity.Visible=false;activityPriority=0;}
    }
    void ShowActivity(string text,int priority=1,int seconds=3) {
        if(closing||priority<activityPriority&&activity.Visible&&DateTime.UtcNow<activityUntil)return;
        activityPriority=priority;activity.Text=text;activity.BackColor=Theme.Surface;activity.ForeColor=Theme.Text;
        activityUntil=seconds==0?DateTime.MaxValue:DateTime.UtcNow.AddSeconds(seconds);activity.Visible=true;activity.BringToFront();
    }
    void EndDropHint(){if(!transferBusy&&activityPriority==2){activity.Visible=false;activityPriority=0;}}
    bool AcceptsFileDrop(DragEventArgs e){try{return SessionTargetBound&&connected&&!closing&&!awaitingChoice&&e.Data!=null&&(e.AllowedEffect&DragDropEffects.Copy)!=0&&e.Data.GetDataPresent(DataFormats.FileDrop);}catch{return false;}}
    void FileDragEnter(object sender,DragEventArgs e){e.Effect=AcceptsFileDrop(e)?DragDropEffects.Copy:DragDropEffects.None;if(e.Effect==DragDropEffects.Copy&&!transferBusy)ShowActivity("松开即可传到手机",2,2);}
    void FileDrop(object sender,DragEventArgs e){if(!AcceptsFileDrop(e))return;try{QueueFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);}catch(ExternalException){ShowActivity("无法读取拖入的文件，请重新拖入",3);}}
    void PickPhoneFiles() {
        if(!connected){ShowActivity("请先连接手机");return;}if(!SessionTargetBound){ShowActivity("正在确认当前手机，请稍后重试",3);return;}
        using(var picker=new OpenFileDialog {Title="选择要传到手机的文件",Multiselect=true,CheckFileExists=true,Filter="所有文件 (*.*)|*.*"})if(picker.ShowDialog(this)==DialogResult.OK)QueueFiles(picker.FileNames);
    }
    void QueueFiles(string[] files) {
        if(!SessionTargetBound||!connected||closing||interactionCancel==null||files==null)return;
        if(files.Length+fileQueue.Count>256){ShowActivity("一次最多传输256个文件",3);return;}
        foreach(string file in files)fileQueue.Enqueue(file);
        if(!transferBusy)transfers=TransferQueuedFiles();
    }
    async Task TransferQueuedFiles() {
        transferBusy=true;string savedMessage=null;int done=0,failed=0;bool scanFailed=false;int generation=interactionGeneration;
        var token=interactionCancel.Token;var target=activeTarget;var control=phoneControl;
        var transfer=new FileTransfer(Path.Combine(core,"adb.exe"),Append);
        try {
            while(fileQueue.Count>0&&generation==interactionGeneration) {
                string source=fileQueue.Dequeue();token.ThrowIfCancellationRequested();activityPriority=0;ShowActivity("正在准备文件…",2,0);
                TransferPlan plan;
                try{plan=await Task.Run(()=>TransferPlan.Create(source),token);}catch(ArgumentException ex){if(generation!=interactionGeneration||token.IsCancellationRequested)return;failed++;ShowActivity(ex.Message,3);continue;}
                bool acceptingProgress=true;
                var progress=new Progress<TransferProgress>(value=>{if(acceptingProgress&&generation==interactionGeneration&&value.Stage!=TransferStage.Complete)ShowActivity(value.Stage==TransferStage.Preparing?"正在准备文件…":"正在传输"+(value.Percent.HasValue?" · "+value.Percent+"%":"…"),2,0);});
                var uploading=transfer.SendAsync(target,plan,progress,token);activeTransferIo=uploading;
                var result=await uploading;activeTransferIo=null;
                acceptingProgress=false;
                if(generation!=interactionGeneration)return;
                if(!result.Success){failed++;ShowActivity(result.Message,3);if(result.Code=="device_not_found"||result.Code=="offline"){failed+=fileQueue.Count;fileQueue.Clear();break;}continue;}
                done++;savedMessage=result.Message;
                if(result.MediaNeedsScan) {
                    ShowActivity("正在更新相册…",2,0);
                    bool scanned=false;
                    for(int attempt=0;attempt<2&&!scanned;attempt++) {
                        try{await control.ScanFileAsync(result.RemotePath,token);scanned=true;}
                        catch(Exception ex){if(generation!=interactionGeneration)return;token.ThrowIfCancellationRequested();controlReady=false;if(attempt==1){scanFailed=true;Append("TRANSFER_MEDIA_SCAN=failed TYPE="+ex.GetType().Name);}}
                    }
                }
            }
            if(generation==interactionGeneration){activityPriority=0;ShowActivity(failed>0?"已保存 "+done+" 个，未完成 "+failed+" 个":scanFailed?"已保存到手机，相册刷新未完成":done==1?savedMessage:"已保存 "+done+" 个文件到手机",1,4);}
        } catch(OperationCanceledException){Append("TRANSFER_QUEUE=cancelled");}
        catch(Exception ex){Append("TRANSFER_QUEUE=failed TYPE="+ex.GetType().Name);if(generation==interactionGeneration){activityPriority=0;ShowActivity("文件未传完，请检查连接后重试",3);}}
        finally {transferBusy=false;if(fileQueue.Count>0&&interactionCancel!=null&&!closing)transfers=TransferQueuedFiles();}
    }
    void ResetKeyboardScope(bool report) {
        bool interrupted=pendingKeyboardActions>0;keyboardEpoch++;pendingKeyboardActions=0;phoneActions.Clear();controlReady=false;
        if(pendingPhoneCopy!=null)pendingPhoneCopy.TrySetCanceled();pendingPhoneCopy=null;
        var old=keyboardCancel;keyboardCancel=interactionCancel==null?null:CancellationTokenSource.CreateLinkedTokenSource(interactionCancel.Token);if(old!=null)old.Cancel();
        if(report&&interrupted&&connected&&!closing)ShowActivity("输入已中断，请确认手机中的文字",3);
    }
    void PrepareComputerInput(){int epoch=keyboardEpoch;if(!controlReady&&CanUsePhoneInput())QueuePhoneAction(async (control,token)=>{await control.PrepareAsync(token);if(epoch==keyboardEpoch&&!token.IsCancellationRequested)controlReady=true;},true);}
    void SubmitComputerText(string text) {
        if(!CanUsePhoneInput()||string.IsNullOrEmpty(text))return;
        QueuePhoneAction(async (control,token)=>{
            bool ascii=true;foreach(char c in text)if(c<' '||c>'~'){ascii=false;break;}
            if(ascii){for(int offset=0;offset<text.Length;offset+=300)await control.InjectAsciiAsync(text.Substring(offset,Math.Min(300,text.Length-offset)),token);}
            else await PastePhoneText(control,text,token);
        });
    }
    void SubmitComputerKey(WindowsImeKey key) {
        if(key.Down&&key.KeyCode==Keys.Escape&&nativeLift){video.CancelGesture();return;}
        if(!key.Down||!CanUsePhoneInput())return;
        bool ctrl=(key.Modifiers&Keys.Control)!=0,shift=(key.Modifiers&Keys.Shift)!=0;
        if((ctrl&&(key.KeyCode==Keys.V||key.KeyCode==Keys.C||key.KeyCode==Keys.X))||(key.KeyCode==Keys.Insert&&(ctrl||shift))||(key.KeyCode==Keys.Delete&&shift&&!ctrl)) {
            if(key.Repeat)return;
            bool paste=ctrl&&key.KeyCode==Keys.V||shift&&key.KeyCode==Keys.Insert;
            int copy=key.KeyCode==Keys.X||shift&&key.KeyCode==Keys.Delete?2:1;
            if(paste) {
                // Snapshot at the gesture, except when this paste follows our own queued copy.
                // Reading the live Windows clipboard after a cold connection could paste unrelated new text.
                Task<string> copying=pendingPhoneCopy==null?null:pendingPhoneCopy.Task;
                string snapshot="";
                try{if(copying==null&&Clipboard.ContainsText())snapshot=Clipboard.GetText(TextDataFormat.UnicodeText);}catch(ExternalException){ShowActivity("剪贴板正忙，请重新粘贴",3);return;}
                QueuePhoneAction(async (control,token)=>{string text=copying==null?snapshot:await copying;token.ThrowIfCancellationRequested();if(text.Length>0)await PastePhoneText(control,text,token);});
            } else {
                var completion=new TaskCompletionSource<string>();pendingPhoneCopy=completion;
                QueuePhoneAction(async (control,token)=>{try{string text=await control.GetClipboardAsync(copy,token);token.ThrowIfCancellationRequested();if(text.Length>0)Clipboard.SetText(text,TextDataFormat.UnicodeText);completion.TrySetResult(text);}catch{completion.TrySetCanceled();throw;}finally{if(pendingPhoneCopy==completion)pendingPhoneCopy=null;}});
            }
            return;
        }
        int code=AndroidKey(key.KeyCode);if(code<0)return;int meta=(ctrl?0x1000:0)|(shift?1:0);
        QueuePhoneAction((control,token)=>control.SendKeyPressAsync(code,meta,token));
    }
    internal static int AndroidKey(Keys key) {
        if(key>=Keys.A&&key<=Keys.Z)return 29+(int)key-(int)Keys.A;
        if(key>=Keys.D0&&key<=Keys.D9)return 7+(int)key-(int)Keys.D0;
        switch(key){case Keys.Back:return 67;case Keys.Delete:return 112;case Keys.Enter:return 66;case Keys.Tab:return 61;case Keys.Escape:return 111;case Keys.Left:return 21;case Keys.Right:return 22;case Keys.Up:return 19;case Keys.Down:return 20;case Keys.Home:return 122;case Keys.End:return 123;case Keys.PageUp:return 92;case Keys.PageDown:return 93;case Keys.Insert:return 124;default:return -1;}
    }
    async void QueuePhoneAction(Func<ScrcpyControlSession,CancellationToken,Task> action,bool quiet=false) {
        if(keyboardCancel==null||phoneControl==null)return;
        int generation=interactionGeneration,epoch=keyboardEpoch;var token=keyboardCancel.Token;var control=phoneControl;if(!quiet)pendingKeyboardActions++;
        phoneActions.Enqueue(async ()=>{try{if(generation!=interactionGeneration||epoch!=keyboardEpoch||token.IsCancellationRequested)return;if(!CanUsePhoneInput()){ResetKeyboardScope(!quiet);return;}await action(control,token);}catch(Exception ex){if(generation==interactionGeneration&&epoch==keyboardEpoch)controlReady=false;Append("COMPUTER_INPUT=failed TYPE="+ex.GetType().Name);if(!quiet&&generation==interactionGeneration&&epoch==keyboardEpoch&&!token.IsCancellationRequested)ShowActivity("输入未完成，请重连后重试",3);}finally{if(!quiet&&epoch==keyboardEpoch)pendingKeyboardActions=Math.Max(0,pendingKeyboardActions-1);}});
        if(drainingInput)return;drainingInput=true;
        try{while(phoneActions.Count>0)await phoneActions.Dequeue()();}finally{drainingInput=false;}
    }
    [DllImport("user32.dll")] static extern bool EnableWindow(IntPtr window,bool enabled);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
}

sealed class InteractionNotice : Label {
    readonly Font ownFont=AppFonts.Create(10F);
    public InteractionNotice(){Font=ownFont;}
    protected override void WndProc(ref Message message){if(message.Msg==0x84){message.Result=new IntPtr(-1);return;}base.WndProc(ref message);}
    protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing)ownFont.Dispose();}
}
