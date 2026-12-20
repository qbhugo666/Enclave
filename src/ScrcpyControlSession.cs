using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// A lazy, independent 5.0.1 control channel. The main scrcpy window keeps its mouse renderer/input.
// No input text, clipboard content, or Android file path is written to diagnostics.
sealed class ScrcpyControlSession : IDisposable {
    internal const int MaxClipboardBytes=(1<<18)-14,MaxScanPathBytes=256;
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    public event Action<string> ClipboardChanged;
    public bool IsConnected {get{lock(gate)return !disposed&&channel!=null;}}
    readonly object gate=new object();
    readonly CancellationTokenSource lifetime=new CancellationTokenSource();
    readonly Func<CancellationToken,Task<Channel>> open;
    readonly Action<string> log;
    readonly int responseTimeout;
    readonly List<Task> cleanupTasks=new List<Task>();
    Task tail=Task.FromResult(0);
    Channel channel;
    bool disposed;
    int generation=1;
    ulong sequence;
    ulong pendingSequence;
    TaskCompletionSource<bool> pendingAck;
    TaskCompletionSource<string> pendingClipboard;
    sealed class PasteEcho {public byte[] Hash;public DateTime Until=DateTime.MaxValue;}
    readonly List<PasteEcho> pasteEchoes=new List<PasteEcho>();

    internal sealed class Channel : IDisposable {
        public readonly Stream Stream;
        readonly Action cleanup;
        int closed;
        public Channel(Stream stream,Action cleanup=null){if(stream==null)throw new ArgumentNullException("stream");Stream=stream;this.cleanup=cleanup;}
        public void Dispose(){if(Interlocked.Exchange(ref closed,1)!=0)return;try{Stream.Dispose();}catch{}if(cleanup!=null)try{cleanup();}catch{}}
    }
    public ScrcpyControlSession(string adb,string server,DeviceTarget target,Action<string> diagnostic=null,bool clipboardAutosync=false) {
        responseTimeout=2000;log=diagnostic;
        open=token=>Task.Run(()=>Start(adb,server,target,token,TrackCleanup,clipboardAutosync),token);
    }
    internal ScrcpyControlSession(Func<CancellationToken,Task<Channel>> open,int responseTimeoutMilliseconds,Action<string> diagnostic=null) {
        if(open==null)throw new ArgumentNullException("open");
        if(responseTimeoutMilliseconds<1)throw new ArgumentOutOfRangeException("responseTimeoutMilliseconds");
        this.open=open;responseTimeout=responseTimeoutMilliseconds;log=diagnostic;
    }
    public Task PrepareAsync(CancellationToken token=default(CancellationToken)) {
        return Enqueue((transport,cancel)=>Task.FromResult(true),token);
    }
    public Task InjectAsciiAsync(string text,CancellationToken token=default(CancellationToken)) {
        byte[] packet=AsciiPacket(text);
        return Enqueue(async (transport,cancel)=>{await Write(transport.Stream,packet,cancel).ConfigureAwait(false);return true;},token);
    }
    public Task PasteTextAsync(string text,CancellationToken token=default(CancellationToken)) {return SetClipboard(text,true,token);}
    public Task SetClipboardAsync(string text,CancellationToken token=default(CancellationToken)) {return SetClipboard(text,false,token);}
    Task SetClipboard(string text,bool paste,CancellationToken token) {
        byte[] bytes=Encode(text,MaxClipboardBytes,"text");
        return Enqueue(async (transport,cancel)=>{
            ulong id;TaskCompletionSource<bool> ack;
            lock(gate){id=++sequence;if(id==0)id=++sequence;pendingSequence=id;pendingAck=ack=Completion<bool>();}
            PasteEcho echo=null;
            if(paste&&ClipboardChanged!=null) {
                using(var hash=SHA256.Create())echo=new PasteEcho {Hash=hash.ComputeHash(bytes)};
                lock(gate){pasteEchoes.RemoveAll(e=>e.Until<DateTime.UtcNow);if(pasteEchoes.Count>=64)pasteEchoes.RemoveAt(0);pasteEchoes.Add(echo);}
            }
            try {
                await Write(transport.Stream,ClipboardPacket(bytes,id,paste),cancel).ConfigureAwait(false);
                await Response(ack.Task,cancel).ConfigureAwait(false);
            } finally {lock(gate){if(ReferenceEquals(pendingAck,ack))pendingAck=null;if(echo!=null)echo.Until=DateTime.UtcNow.AddMilliseconds(300);}}
            return true;
        },token);
    }
    public Task SendKeyAsync(int action,int keycode,int meta,CancellationToken token=default(CancellationToken)) {
        byte[] packet=KeyPacket(action,keycode,meta);
        return Enqueue(async (transport,cancel)=>{await Write(transport.Stream,packet,cancel).ConfigureAwait(false);return true;},token);
    }
    public Task SendKeyPressAsync(int keycode,int meta,CancellationToken token=default(CancellationToken)) {
        byte[] packet=KeyPressPacket(keycode,meta);
        // One queue item and one write: no application cancellation/interleaving point between DOWN and UP.
        return Enqueue(async (transport,cancel)=>{await Write(transport.Stream,packet,cancel).ConfigureAwait(false);return true;},token);
    }
    public Task ScanFileAsync(string path,CancellationToken token=default(CancellationToken)) {
        if(string.IsNullOrEmpty(path) || path[0]!='/' || path.IndexOf('\0')>=0)throw new ArgumentException("需要有效的手机绝对路径。","path");
        byte[] packet=ScanPacket(path);
        // 5.0.1 does not acknowledge SCAN_FILE. Completion means sent, not indexed.
        return Enqueue(async (transport,cancel)=>{await Write(transport.Stream,packet,cancel).ConfigureAwait(false);return true;},token);
    }
    public Task<string> GetClipboardAsync(int copyKey=1,CancellationToken token=default(CancellationToken)) {
        if(copyKey<0 || copyKey>2)throw new ArgumentOutOfRangeException("copyKey");
        return Enqueue(async (transport,cancel)=>{
            TaskCompletionSource<string> completion;lock(gate)pendingClipboard=completion=Completion<string>();
            try {
                await Write(transport.Stream,new byte[]{8,(byte)copyKey},cancel).ConfigureAwait(false);
                return await Response(completion.Task,cancel).ConfigureAwait(false);
            } finally {lock(gate){if(ReferenceEquals(pendingClipboard,completion))pendingClipboard=null;}}
        },token);
    }
    Task<T> Enqueue<T>(Func<Channel,CancellationToken,Task<T>> operation,CancellationToken token) {
        lock(gate) {
            int expected=generation;Task previous=tail;
            var next=Run(previous,operation,expected,token);
            // Observe failures without changing the result returned to its caller.
            tail=next.ContinueWith(t=>{if(t.IsFaulted){var ignored=t.Exception;}},CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            return next;
        }
    }
    async Task<T> Run<T>(Task previous,Func<Channel,CancellationToken,Task<T>> operation,int expected,CancellationToken token) {
        await previous.ConfigureAwait(false);
        using(var cancel=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token)) {
            Channel current=null;bool started=false;
            try {
                Check(expected);cancel.Token.ThrowIfCancellationRequested();
                started=true;
                current=await EnsureConnected(expected,cancel.Token).ConfigureAwait(false);
                cancel.CancelAfter(responseTimeout+1000);
                using(cancel.Token.Register(()=>Break(current,expected))) {
                    T result=await operation(current,cancel.Token).ConfigureAwait(false);
                    cancel.Token.ThrowIfCancellationRequested();Check(expected);return result;
                }
            } catch {
                if(started)Break(current,expected);
                if(token.IsCancellationRequested)throw new OperationCanceledException(token);
                if(lifetime.IsCancellationRequested)throw new ObjectDisposedException("ScrcpyControlSession");
                if(cancel.IsCancellationRequested)throw new TimeoutException("手机控制操作超时，未自动重发操作。");
                throw;
            }
        }
    }
    async Task<Channel> EnsureConnected(int expected,CancellationToken token) {
        lock(gate){Check(expected);if(channel!=null)return channel;}
        Channel created=await open(token).ConfigureAwait(false);
        try {
            token.ThrowIfCancellationRequested();
            lock(gate){Check(expected);channel=created;}
            Observe(ReadMessages(created,expected));
            Log("CONTROL_CHANNEL=ready");return created;
        } catch {created.Dispose();throw;}
    }
    async Task ReadMessages(Channel source,int expected) {
        try {
            var header=new byte[8];
            while(true) {
                await ReadExact(source.Stream,header,1,lifetime.Token).ConfigureAwait(false);
                int type=header[0];
                if(type==1) {
                    await ReadExact(source.Stream,header,8,lifetime.Token).ConfigureAwait(false);
                    ulong id=Read64(header);TaskCompletionSource<bool> ack=null;
                    lock(gate){if(expected==generation && ReferenceEquals(channel,source) && pendingSequence==id)ack=pendingAck;}
                    if(ack!=null)ack.TrySetResult(true);
                } else if(type==0) {
                    await ReadExact(source.Stream,header,4,lifetime.Token).ConfigureAwait(false);
                    uint size=Read32(header,0);if(size>(1<<18)-5)throw new InvalidDataException("控制通道返回长度无效。");
                    var bytes=new byte[(int)size];await ReadExact(source.Stream,bytes,bytes.Length,lifetime.Token).ConfigureAwait(false);
                    TaskCompletionSource<string> clipboard=null;
                    lock(gate){if(expected==generation && ReferenceEquals(channel,source))clipboard=pendingClipboard;}
                    string text;try{text=Utf8.GetString(bytes);}catch(DecoderFallbackException){throw new InvalidDataException("控制通道返回编码无效。");}
                    if(clipboard!=null)clipboard.TrySetResult(text);
                    else {Action<string> changed;lock(gate)changed=expected==generation&&ReferenceEquals(channel,source)&&!ConsumePasteEcho(bytes)?ClipboardChanged:null;if(changed!=null)try{changed(text);}catch{}}
                } else if(type==2) {
                    await ReadExact(source.Stream,header,4,lifetime.Token).ConfigureAwait(false);
                    int remaining=(header[2]<<8)|header[3];var discard=new byte[1024];
                    while(remaining>0){int count=Math.Min(remaining,discard.Length);await ReadExact(source.Stream,discard,count,lifetime.Token).ConfigureAwait(false);remaining-=count;}
                } else throw new InvalidDataException("控制通道返回类型无效。");
            }
        } catch {Break(source,expected);}
    }
    async Task<T> Response<T>(Task<T> response,CancellationToken token) {
        Task finished=await Task.WhenAny(response,Task.Delay(responseTimeout,token)).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if(!ReferenceEquals(finished,response))throw new TimeoutException("手机控制响应超时，未自动重发操作。");
        return await response.ConfigureAwait(false);
    }
    // Some IMEs emit one extra notification after injected PASTE. Suppress only one
    // matching notification during the request / 300ms ACK grace, not later real copies.
    // Memory holds bounded hashes, never a clipboard history or diagnostic text.
    bool ConsumePasteEcho(byte[] bytes) {
        pasteEchoes.RemoveAll(e=>e.Until<DateTime.UtcNow);if(pasteEchoes.Count==0)return false;
        byte[] digest;using(var hash=SHA256.Create())digest=hash.ComputeHash(bytes);
        for(int i=0;i<pasteEchoes.Count;i++){bool same=true;for(int j=0;j<digest.Length;j++)if(digest[j]!=pasteEchoes[i].Hash[j]){same=false;break;}if(same){pasteEchoes.RemoveAt(i);return true;}}
        return false;
    }
    static TaskCompletionSource<T> Completion<T>() {
        var completion=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        completion.Task.ContinueWith(t=>{var ignored=t.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        return completion;
    }
    static void Observe(Task task){task.ContinueWith(t=>{var ignored=t.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);}
    void Check(int expected){if(disposed)throw new ObjectDisposedException("ScrcpyControlSession");if(expected!=generation)throw new OperationCanceledException("控制连接已变化，旧操作已丢弃。");}
    void Break(Channel source,int expected) {
        Channel close=null;
        lock(gate) {
            if(expected!=generation || source!=null && !ReferenceEquals(channel,source))return;
            generation++;close=channel;channel=null;
            pasteEchoes.Clear();
            if(pendingAck!=null)pendingAck.TrySetException(new IOException("手机控制连接已断开。"));
            if(pendingClipboard!=null)pendingClipboard.TrySetException(new IOException("手机控制连接已断开。"));
            pendingAck=null;pendingClipboard=null;
        }
        if(close!=null)close.Dispose();Log("CONTROL_CHANNEL=closed");
    }
    public void Dispose() {
        Channel close;
        lock(gate) {
            if(disposed)return;disposed=true;generation++;close=channel;channel=null;
            pasteEchoes.Clear();
            if(pendingAck!=null)pendingAck.TrySetCanceled();if(pendingClipboard!=null)pendingClipboard.TrySetCanceled();
            pendingAck=null;pendingClipboard=null;
        }
        lifetime.Cancel();if(close!=null)close.Dispose();
    }
    public async Task CloseAsync() {
        Dispose();Task outstanding;lock(gate)outstanding=tail;
        await outstanding.ConfigureAwait(false);
        Task[] cleanup;lock(gate)cleanup=cleanupTasks.ToArray();
        await Task.WhenAll(cleanup).ConfigureAwait(false);
    }
    public bool Drain(int milliseconds) {if(milliseconds<0)throw new ArgumentOutOfRangeException("milliseconds");try{return CloseAsync().Wait(milliseconds);}catch{return false;}}
    void TrackCleanup(Task task){lock(gate)cleanupTasks.Add(task);}
    void Log(string value){if(log!=null)try{log(value);}catch{}}
    static async Task Write(Stream stream,byte[] packet,CancellationToken token){token.ThrowIfCancellationRequested();await stream.WriteAsync(packet,0,packet.Length,token).ConfigureAwait(false);}
    internal static async Task ReadExact(Stream stream,byte[] buffer,int count,CancellationToken token) {
        int position=0;
        while(position<count){int got=await stream.ReadAsync(buffer,position,count-position,token).ConfigureAwait(false);if(got==0)throw new EndOfStreamException("手机控制连接已结束。");position+=got;}
    }
    static byte[] Encode(string value,int maximum,string parameter) {
        if(value==null)throw new ArgumentNullException(parameter);
        if(value.Length>maximum)throw new ArgumentException("内容超过控制协议长度限制。",parameter);
        try {byte[] data=Utf8.GetBytes(value);if(data.Length>maximum)throw new ArgumentException("内容超过控制协议长度限制。",parameter);return data;}
        catch(EncoderFallbackException){throw new ArgumentException("内容包含无法编码的字符。",parameter);}
    }
    internal static byte[] ClipboardPacket(byte[] text,ulong sequence,bool paste=true) {
        if(text==null || text.Length>MaxClipboardBytes || sequence==0)throw new ArgumentException("无效的剪贴板请求。");
        var packet=new byte[14+text.Length];packet[0]=9;Write64(packet,1,sequence);packet[9]=(byte)(paste?1:0);Write32(packet,10,(uint)text.Length);Buffer.BlockCopy(text,0,packet,14,text.Length);return packet;
    }
    internal static byte[] KeyPacket(int action,int keycode,int meta) {
        if(action<0 || action>1 || keycode<0)throw new ArgumentException("无效的按键请求。");
        var packet=new byte[14];packet[0]=0;packet[1]=(byte)action;Write32(packet,2,(uint)keycode);Write32(packet,10,unchecked((uint)meta));return packet;
    }
    internal static byte[] KeyPressPacket(int keycode,int meta) {
        byte[] down=KeyPacket(0,keycode,meta),up=KeyPacket(1,keycode,meta);
        var packet=new byte[down.Length+up.Length];Buffer.BlockCopy(down,0,packet,0,down.Length);Buffer.BlockCopy(up,0,packet,down.Length,up.Length);return packet;
    }
    internal static byte[] ScanPacket(string path) {
        byte[] bytes=Encode(path,MaxScanPathBytes,"path");var packet=new byte[5+bytes.Length];packet[0]=22;Write32(packet,1,(uint)bytes.Length);Buffer.BlockCopy(bytes,0,packet,5,bytes.Length);return packet;
    }
    internal static byte[] AsciiPacket(string text) {
        if(text==null)throw new ArgumentNullException("text");
        if(text.Length>300)throw new ArgumentException("ASCII输入超过协议长度限制。","text");
        foreach(char value in text)if(value>127 || value<32 && value!='\r' && value!='\n' && value!='\t' || value==127)throw new ArgumentException("仅支持可打印ASCII、回车、换行和制表符。","text");
        byte[] bytes=Utf8.GetBytes(text);var packet=new byte[5+bytes.Length];packet[0]=1;Write32(packet,1,(uint)bytes.Length);Buffer.BlockCopy(bytes,0,packet,5,bytes.Length);return packet;
    }
    static void Write32(byte[] buffer,int offset,uint value){for(int i=3;i>=0;i--){buffer[offset+i]=(byte)value;value>>=8;}}
    static void Write64(byte[] buffer,int offset,ulong value){for(int i=7;i>=0;i--){buffer[offset+i]=(byte)value;value>>=8;}}
    static uint Read32(byte[] buffer,int offset){return ((uint)buffer[offset]<<24)|((uint)buffer[offset+1]<<16)|((uint)buffer[offset+2]<<8)|buffer[offset+3];}
    static ulong Read64(byte[] buffer){ulong value=0;for(int i=0;i<8;i++)value=(value<<8)|buffer[i];return value;}

    internal static string ServerOptions(string scid,bool clipboardAutosync=false) {
        if(!System.Text.RegularExpressions.Regex.IsMatch(scid??"",@"\A[0-7][0-9a-f]{7}\z"))throw new ArgumentException("Invalid control session id");
        return "5.0.1 scid="+scid+" log_level=error video=false audio=false control=true tunnel_forward=true clipboard_autosync="+(clipboardAutosync?"true":"false")+" cleanup=false power_on=false send_device_meta=false send_dummy_byte=true";
    }
    internal static string QuoteArgument(string value) {
        var quoted=new StringBuilder("\"");int slashes=0;
        foreach(char c in value){if(c=='\\'){slashes++;continue;}if(c=='\"'){quoted.Append('\\',slashes*2+1).Append(c);slashes=0;continue;}quoted.Append('\\',slashes).Append(c);slashes=0;}
        quoted.Append('\\',slashes*2).Append('"');return quoted.ToString();
    }
    static Channel Start(string adb,string server,DeviceTarget target,CancellationToken token,Action<Task> trackCleanup,bool clipboardAutosync) {
        if(string.IsNullOrEmpty(adb) || string.IsNullOrEmpty(server) || target==null)throw new ArgumentException("缺少控制组件。");
        if(!File.Exists(server))throw new FileNotFoundException("找不到手机控制组件。");
        var random=new byte[4];using(var generator=RandomNumberGenerator.Create())generator.GetBytes(random);
        string scid=(BitConverter.ToInt32(random,0)&0x7fffffff).ToString("x8");
        var resources=new OwnedServer(adb,target,scid,clipboardAutosync);
        trackCleanup(resources.Completion);
        try {
            using(var budget=CancellationTokenSource.CreateLinkedTokenSource(token)) {
                budget.CancelAfter(7000);CancellationToken cancel=budget.Token;
                var pushed=AdbCommand.RunDetailed(adb,target.Selector+" push "+QuoteArgument(server)+" "+resources.RemoteJar,4000,cancel);
                if(!pushed.Success)throw new IOException("手机控制组件准备失败。");
                var forwarded=AdbCommand.RunDetailed(adb,target.Selector+" forward tcp:0 localabstract:scrcpy_"+scid,1800,cancel);
                int port;
                if(!forwarded.Success || !int.TryParse(forwarded.Output.Trim(),out port) || port<1 || port>65535)throw new IOException("手机控制通道转发失败。");
                resources.Port=port;resources.Launch();
                var watch=Stopwatch.StartNew();
                while(watch.ElapsedMilliseconds<4500) {
                    cancel.ThrowIfCancellationRequested();
                    var client=new TcpClient();
                    try {
                        using(cancel.Register(()=>{try{client.Close();}catch{}})) {
                            var connect=client.BeginConnect(IPAddress.Loopback,port,null,null);
                            using(var wait=connect.AsyncWaitHandle){if(!wait.WaitOne(250))throw new IOException("Control socket not ready");}
                            client.EndConnect(connect);client.NoDelay=true;client.ReceiveTimeout=300;
                            var stream=client.GetStream();if(stream.ReadByte()!=0)throw new IOException("Control handshake not ready");
                            client.ReceiveTimeout=0;
                            // The dex is already loaded; like official CleanUp, unlink this session's private jar.
                            AdbCommand.Run(adb,target.Selector+" shell rm -f "+resources.RemoteJar,800,cancel);
                            resources.Client=client;
                            return new Channel(stream,resources.Dispose);
                        }
                    } catch {client.Close();cancel.ThrowIfCancellationRequested();}
                    if(cancel.WaitHandle.WaitOne(60))cancel.ThrowIfCancellationRequested();
                }
                throw new TimeoutException("手机控制通道启动超时。");
            }
        } catch(OperationCanceledException){resources.Dispose();if(token.IsCancellationRequested)throw;throw new TimeoutException("手机控制通道启动超时。");}
        catch{resources.Dispose();throw;}
    }
    sealed class OwnedServer : IDisposable {
        readonly string adb,scid;
        readonly bool clipboardAutosync;
        readonly DeviceTarget target;
        readonly TaskCompletionSource<int> pid=new TaskCompletionSource<int>();
        readonly TaskCompletionSource<bool> finished=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly object processGate=new object();
        Process process;
        int disposed;
        public readonly string RemoteJar;
        public int Port;
        public TcpClient Client;
        public Task Completion {get{return finished.Task;}}
        public OwnedServer(string adb,DeviceTarget target,string scid,bool clipboardAutosync){this.clipboardAutosync=clipboardAutosync;this.adb=adb;this.target=target;this.scid=scid;RemoteJar="/data/local/tmp/enclave-control_"+scid+".jar";}
        public void Launch() {
            // The bootstrap cannot exec Java until its PID has reached this client.
            // Cancelling before that point closes stdin and makes read/guard exit safely.
            string script="echo __ENCLAVE_CONTROL_PID__=$$; read __enclave_start; [ \"$__enclave_start\" = ENCLAVE_START ] || exit 1; export CLASSPATH="+RemoteJar+"; exec app_process / com.genymobile.scrcpy.Server "+ServerOptions(scid,clipboardAutosync);
            var created=new Process {StartInfo=new ProcessStartInfo(adb,target.Selector+" shell -T "+QuoteArgument(script)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8}};
            const string marker="__ENCLAVE_CONTROL_PID__=";
            created.OutputDataReceived+=(s,e)=>{
                int value;
                if(e.Data==null || !e.Data.StartsWith(marker,StringComparison.Ordinal) || !int.TryParse(e.Data.Substring(marker.Length),out value) || value<=1)return;
                pid.TrySetResult(value);
                lock(processGate){if(disposed==0 && ReferenceEquals(process,created))try{created.StandardInput.Write("ENCLAVE_START\n");created.StandardInput.Flush();}catch{}}
            };
            created.ErrorDataReceived+=(s,e)=>{};
            lock(processGate){if(disposed!=0){created.Dispose();throw new ObjectDisposedException("Control server");}process=created;created.Start();created.BeginOutputReadLine();created.BeginErrorReadLine();}
        }
        public void Dispose() {
            if(Interlocked.Exchange(ref disposed,1)!=0)return;
            if(Client!=null)try{Client.Close();}catch{}
            lock(processGate){if(process!=null){try{if(!process.HasExited)process.Kill();}catch{}try{process.Dispose();}catch{}process=null;}}
            // Only owned SCID/PID/forward/jar are eligible; never kill-server, pkill, or remove-all.
            Task.Run(()=>{
                try {
                    if(pid.Task.Wait(300)) {
                        int value=pid.Task.Result;
                        string script="if ( [ -r /proc/"+value+"/environ ] && tr '\\000' ' ' < /proc/"+value+"/environ | grep -F 'CLASSPATH="+RemoteJar+" ' >/dev/null ) || ( [ -r /proc/"+value+"/cmdline ] && tr '\\000' ' ' < /proc/"+value+"/cmdline | grep -F '"+RemoteJar+"' >/dev/null ); then kill "+value+"; fi";
                        AdbCommand.Run(adb,target.Selector+" shell -T "+QuoteArgument(script),1000,CancellationToken.None);
                    }
                    string forwards=AdbCommand.Run(adb,"forward --list",1000,CancellationToken.None)??"";
                    foreach(string line in forwards.Split('\n')) {
                        string[] columns=line.Trim().Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                        int mapped;
                        if(columns.Length==3 && columns[2]=="localabstract:scrcpy_"+scid && columns[1].StartsWith("tcp:",StringComparison.Ordinal) && int.TryParse(columns[1].Substring(4),out mapped) && mapped>0 && mapped<=65535)
                            AdbCommand.Run(adb,"forward --remove tcp:"+mapped,1000,CancellationToken.None);
                    }
                    AdbCommand.Run(adb,target.Selector+" shell rm -f "+RemoteJar,800,CancellationToken.None);
                } catch{} finally {finished.TrySetResult(true);}
            });
        }
    }
}
