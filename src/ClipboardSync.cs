using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// UI-thread coordinator. Only notifications carry clipboard data; Tick retries failed work,
// not clipboard polling. Session disposal invalidates queued UI callbacks and network writes.
sealed class ClipboardSync : IDisposable {
    readonly ScrcpyControlSession control;
    readonly Action<Action> post;
    readonly Func<uint> sequence;
    readonly Func<string> read;
    readonly Action<string> write,notice;
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    uint observed;
    long localRevision,remoteLocalRevision;
    string pending,remoteRetry;
    uint remoteSequence;
    bool disposed,busy,reportedFailure;
    int localRetries,remoteRetries;
    DateTime nextConnect=DateTime.MinValue,nextLocal,nextRemote;
    public ClipboardSync(ScrcpyControlSession control,Action<Action> post,Func<uint> sequence,Func<string> read,Action<string> write,Action<string> notice) {
        this.control=control;this.post=post;this.sequence=sequence;this.read=read;this.write=write;this.notice=notice;
        observed=sequence();control.ClipboardChanged+=PhoneChanged;
    }
    public Task PasteTextAsync(string text,CancellationToken token){return control.PasteTextAsync(text,token);}
    internal static bool Supported(string text) {
        if(string.IsNullOrEmpty(text)||text.Length>ScrcpyControlSession.MaxClipboardBytes)return false;
        try{return new UTF8Encoding(false,true).GetByteCount(text)<=ScrcpyControlSession.MaxClipboardBytes;}catch(EncoderFallbackException){return false;}
    }
    public void LocalChanged() {
        if(disposed)return;
        uint before=sequence();if(before==observed){localRetries=0;return;}
        try {
            string text=read();if(sequence()!=before)throw new IOException();
            observed=before;Interlocked.Increment(ref localRevision);localRetries=0;remoteRetry=null;
            pending=Supported(text)?text:null;
            if(text!=null&&text.Length>0&&pending==null)notice("文字过长，未同步");
            Pump();
        } catch(ExternalException){RetryLocal();}catch(IOException){RetryLocal();}
    }
    void RetryLocal(){if(++localRetries<=6)nextLocal=DateTime.UtcNow.AddMilliseconds(50);else{observed=sequence();localRetries=0;notice("剪贴板正忙，请重新复制");}}
    void PhoneChanged(string text) {
        if(!Supported(text))return;
        long revision=Interlocked.Read(ref localRevision);uint atArrival=sequence();
        post(()=>ApplyPhone(text,atArrival,revision));
    }
    void ApplyPhone(string text,uint expected,long revision) {
        if(disposed||Interlocked.Read(ref localRevision)!=revision||(sequence()!=expected&&sequence()!=observed))return; // A newer local copy wins over delayed UI work.
        try {
            uint before=sequence();string current=read();if(sequence()!=before)return;
            if(current!=text)write(text);
            observed=sequence();localRetries=0;remoteRetry=null;remoteRetries=0;
            // An older outbound write may still be in flight. Restore the newer phone copy
            // after its ACK rather than leaving the two clipboards with different contents.
            if(busy)pending=text;
        } catch(ExternalException){RetryRemote(text,expected,revision);}catch(IOException){RetryRemote(text,expected,revision);}
    }
    void RetryRemote(string text,uint expected,long revision){if(++remoteRetries<=6){remoteRetry=text;remoteSequence=expected;remoteLocalRevision=revision;nextRemote=DateTime.UtcNow.AddMilliseconds(50);}else{remoteRetry=null;remoteRetries=0;notice("剪贴板正忙，请重新复制");}}
    public void Tick() {
        if(disposed)return;
        if(localRetries>0&&DateTime.UtcNow>=nextLocal)LocalChanged();
        if(remoteRetry!=null&&DateTime.UtcNow>=nextRemote){string text=remoteRetry;remoteRetry=null;ApplyPhone(text,remoteSequence,remoteLocalRevision);}
        if(!busy&&(pending!=null||!control.IsConnected&&DateTime.UtcNow>=nextConnect))Pump();
    }
    async void Pump() {
        if(disposed||busy||!control.IsConnected&&DateTime.UtcNow<nextConnect)return;
        busy=true;
        try {
            await control.PrepareAsync(cancel.Token);
            while(!disposed&&pending!=null){string text=pending;pending=null;await control.SetClipboardAsync(text,cancel.Token);}
            reportedFailure=false;
        } catch(Exception) {
            if(!disposed){pending=null;nextConnect=DateTime.UtcNow.AddSeconds(3);if(!reportedFailure){reportedFailure=true;notice("剪贴板同步中断，正在重连；请稍后重新复制");}}
        } finally {busy=false;}
    }
    public void Dispose(){if(disposed)return;disposed=true;pending=remoteRetry=null;control.ClipboardChanged-=PhoneChanged;cancel.Cancel();control.Dispose();}
    public Task CloseAsync(){Dispose();return control.CloseAsync();}
}

// Message-only Windows listener: no hidden polling loop, tray app or global keyboard hook.
sealed class ClipboardListener : NativeWindow,IDisposable {
    readonly Action changed;
    public ClipboardListener(Action changed) {
        this.changed=changed;CreateHandle(new CreateParams {Caption="Enclave Clipboard",Parent=new IntPtr(-3)});
        if(!AddClipboardFormatListener(Handle)){DestroyHandle();throw new ExternalException("Clipboard listener unavailable");}
    }
    public static uint Sequence(){return GetClipboardSequenceNumber();}
    public static string Read(){return Clipboard.ContainsText(TextDataFormat.UnicodeText)?Clipboard.GetText(TextDataFormat.UnicodeText):null;}
    protected override void WndProc(ref Message message){if(message.Msg==0x31D){changed();message.Result=IntPtr.Zero;return;}base.WndProc(ref message);}
    public void Dispose(){if(Handle==IntPtr.Zero)return;RemoveClipboardFormatListener(Handle);DestroyHandle();}
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr window);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr window);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
}
