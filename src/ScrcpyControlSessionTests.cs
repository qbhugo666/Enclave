using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

static class ScrcpyControlSessionTests {
    public static void Run() {
        Packets();Task.Run(async ()=>{await OrderingAndReads();await TimeoutAndCancellation();}).GetAwaiter().GetResult();
        Console.WriteLine("PASS: scrcpy 5.0.1 control golden bytes, lazy ordered commands, fragmented ACK/clipboard, drain, timeout, generation and disposal.");
    }
    static void Packets() {
        byte[] text=Encoding.UTF8.GetBytes("中文😀");
        Assert(Hex(ScrcpyControlSession.ClipboardPacket(text,0x0102030405060708UL))=="090102030405060708010000000AE4B8ADE69687F09F9880","Clipboard wire format/Unicode mismatch");
        Assert(Hex(ScrcpyControlSession.KeyPacket(0,66,0x1000))=="0000000000420000000000001000","Key down wire format mismatch");
        Assert(Hex(ScrcpyControlSession.KeyPacket(1,67,0))=="0001000000430000000000000000","Key up wire format mismatch");
        Assert(Hex(ScrcpyControlSession.KeyPressPacket(66,0x1000))=="00000000004200000000000010000001000000420000000000001000","Atomic key press golden bytes mismatch");
        Assert(Hex(ScrcpyControlSession.ScanPacket("/sdcard/a.jpg"))=="160000000D2F7364636172642F612E6A7067","Scan wire format mismatch");
        Assert(Hex(ScrcpyControlSession.AsciiPacket("Ab9\n\t"))=="01000000054162390A09","ASCII injection frame mismatch");
        Assert(ScrcpyControlSession.AsciiPacket(new string('a',300)).Length==305,"Exact ASCII protocol limit was rejected");
        string options=ScrcpyControlSession.ServerOptions("1234abcd");
        foreach(string required in new[]{"5.0.1 scid=1234abcd","video=false","audio=false","control=true","tunnel_forward=true","clipboard_autosync=false","cleanup=false","power_on=false","send_device_meta=false","send_dummy_byte=true"})Assert(options.Contains(required),"Headless server contract missing "+required);
        bool rejected=false;try{ScrcpyControlSession.ServerOptions("1;echo BAD");}catch(ArgumentException){rejected=true;}Assert(rejected,"Unsafe server id accepted");
        Assert(ScrcpyControlSession.QuoteArgument("E:\\control folder\\file.jar")=="\"E:\\control folder\\file.jar\"","Windows argument quoting mismatch");
        rejected=false;try{ScrcpyControlSession.ScanPacket(new string('中',90));}catch(ArgumentException){rejected=true;}Assert(rejected,"Oversize UTF-8 path was silently truncated");
        rejected=false;try{ScrcpyControlSession.AsciiPacket("中文");}catch(ArgumentException){rejected=true;}Assert(rejected,"Non-ASCII input entered the legacy injection path");
        rejected=false;try{ScrcpyControlSession.AsciiPacket(new string('a',301));}catch(ArgumentException){rejected=true;}Assert(rejected,"Oversize ASCII was silently truncated");
    }
    static async Task OrderingAndReads() {
        var wire=new FakeDuplex();int opens=0,closes=0;
        using(var session=new ScrcpyControlSession(t=>{Interlocked.Increment(ref opens);return Task.FromResult(new ScrcpyControlSession.Channel(wire,()=>Interlocked.Increment(ref closes)));},700)) {
            Assert(opens==0,"Control server started before the first explicit operation");
            await session.PrepareAsync();Assert(opens==1 && wire.Count==0,"Preparation sent an input/clipboard message or failed to warm the lazy channel");
            Task paste=session.PasteTextAsync("测试输入");Task key=session.SendKeyPressAsync(66,0);
            await Wait(()=>wire.Count==1);
            Assert(!paste.IsCompleted && !key.IsCompleted,"A following command passed an unacknowledged paste");
            byte[] first=wire.Packet(0);
            wire.Incoming(new byte[]{2,0,1,0,3,5,6,7}); // Unexpected UHID output must be drained.
            wire.Incoming(ClipboardReply("不应返回的旧内容")); // No GET_CLIPBOARD is pending: discard.
            wire.Incoming(Ack(2));await Task.Delay(20);
            Assert(!paste.IsCompleted,"A stale ACK completed the wrong sequence");
            wire.Incoming(Ack(Sequence(first)));
            await paste;await key;
            Assert(wire.Count==2 && wire.Packet(1).Length==28 && wire.Packet(1)[0]==0 && wire.Packet(1)[1]==0 && wire.Packet(1)[14]==0 && wire.Packet(1)[15]==1,"Key pair was split into writes or command order changed after ACK");
            wire.OnWrite=packet=>{if(packet[0]==8){Assert(packet[1]==2,"CUT action was not encoded");wire.Incoming(ClipboardReply("中文内容😀"));}};
            string copied=await session.GetClipboardAsync(2);
            Assert(copied=="中文内容😀","Fragmented UTF-8 clipboard response was corrupted");
            await session.ScanFileAsync("/sdcard/Download/example.jpg");
            Assert(opens==1 && wire.Count==4 && wire.Packet(3)[0]==22,"A session was not reused or scan required an unsupported ACK");
        }
        Assert(closes==1 && wire.Closed,"Session disposal did not close only its owned transport");
    }
    static async Task TimeoutAndCancellation() {
        var first=new FakeDuplex();var second=new FakeDuplex();int opens=0;
        using(var session=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(Interlocked.Increment(ref opens)==1?first:second)),60)) {
            bool timeout=false;try{await session.PasteTextAsync("只发一次");}catch(TimeoutException){timeout=true;}
            Assert(timeout && first.Count==1 && first.Closed,"ACK timeout retried a possibly applied paste or left it connected");
            second.OnWrite=packet=>{if(packet[0]==9)second.Incoming(Ack(Sequence(packet)));};
            await session.PasteTextAsync("新的明确操作");
            Assert(opens==2 && second.Count==1,"A later explicit operation did not obtain a new generation");
        }
        var cancelled=new CancellationTokenSource();cancelled.Cancel();opens=0;
        using(var session=new ScrcpyControlSession(t=>{Interlocked.Increment(ref opens);return Task.FromResult(new ScrcpyControlSession.Channel(new FakeDuplex()));},60)) {
            bool stopped=false;try{await session.SendKeyAsync(0,66,0,cancelled.Token);}catch(OperationCanceledException){stopped=true;}
            Assert(stopped && opens==0,"A pre-cancelled action started a server");
        }
        cancelled.Dispose();
        var pendingWire=new FakeDuplex();
        using(var session=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(pendingWire)),1000))
        using(var cancel=new CancellationTokenSource()) {
            Task paste=session.PasteTextAsync("取消中的操作",cancel.Token);await Wait(()=>pendingWire.Count==1);cancel.Cancel();
            bool stopped=false;try{await paste;}catch(OperationCanceledException){stopped=true;}
            Assert(stopped && pendingWire.Closed && pendingWire.Count==1,"Cancelling a pending operation did not release its own channel");
        }
        var disposedWire=new FakeDuplex();
        var disposedSession=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(disposedWire)),1000);
        Task old=disposedSession.PasteTextAsync("旧会话"),queued=disposedSession.SendKeyAsync(0,66,0);await Wait(()=>disposedWire.Count==1);disposedSession.Dispose();
        await Failed(old);await Failed(queued);Assert(disposedWire.Count==1,"Disposed generation still sent a queued key");
        disposedSession.Dispose();
        var opening=new TaskCompletionSource<ScrcpyControlSession.Channel>();var lateWire=new FakeDuplex();
        disposedSession=new ScrcpyControlSession(t=>opening.Task,1000);Task late=disposedSession.SendKeyAsync(0,66,0);Task closed=disposedSession.CloseAsync();
        Assert(!closed.IsCompleted,"CloseAsync did not await a still-opening owned connection");
        opening.SetResult(new ScrcpyControlSession.Channel(lateWire));await Failed(late);await closed;
        Assert(lateWire.Closed && lateWire.Count==0,"A late startup result survived session disposal");
        opens=0;
        using(var session=new ScrcpyControlSession(t=>{Interlocked.Increment(ref opens);return Task.FromResult(new ScrcpyControlSession.Channel(new FakeDuplex()));},60)) {
            bool rejected=false;try{await session.PasteTextAsync(new string('中',90000));}catch(ArgumentException){rejected=true;}Assert(rejected && opens==0,"Oversize text started a server or was truncated");
            rejected=false;try{await session.PasteTextAsync("\uD800");}catch(ArgumentException){rejected=true;}Assert(rejected && opens==0,"Invalid Unicode started a server");
            rejected=false;try{await session.ScanFileAsync("relative.jpg");}catch(ArgumentException){rejected=true;}Assert(rejected && opens==0,"Relative media path was accepted");
        }
        var malformed=new FakeDuplex();malformed.OnWrite=p=>{if(p[0]==8)malformed.Incoming(new byte[]{0,0,4,0,0});};
        using(var session=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(malformed)),200)) {
            await Failed(session.GetClipboardAsync());Assert(malformed.Closed,"Oversize incoming clipboard frame was not rejected");
        }
        var atomic=new FakeDuplex();
        using(var session=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(atomic)),1000))
        using(var cancel=new CancellationTokenSource()) {
            Task barrier=session.PasteTextAsync("顺序屏障");await Wait(()=>atomic.Count==1);
            atomic.OnWrite=packet=>{if(packet[0]==0){Assert(packet.Length==28,"Cancellation exposed a partial key write");cancel.Cancel();}};
            Task press=session.SendKeyPressAsync(66,0,cancel.Token),scan=session.ScanFileAsync("/sdcard/Download/next.jpg");
            atomic.Incoming(Ack(Sequence(atomic.Packet(0))));await barrier;await Failed(press);await Failed(scan);
            Assert(atomic.Count==2 && atomic.Packet(1).Length==28,"A cancelled key pair was split, retried, or let a following scan pass");
        }
    }
    static async Task Failed(Task task){bool failed=false;try{await task;}catch{failed=true;}Assert(failed,"Old session completed successfully");}
    static async Task Wait(Func<bool> value){for(int i=0;i<200;i++){if(value())return;await Task.Delay(5);}throw new Exception("Fake transport did not reach the expected point");}
    static ulong Sequence(byte[] packet){ulong value=0;for(int i=1;i<=8;i++)value=(value<<8)|packet[i];return value;}
    static byte[] Ack(ulong sequence){var value=new byte[9];value[0]=1;for(int i=8;i>=1;i--){value[i]=(byte)sequence;sequence>>=8;}return value;}
    static byte[] ClipboardReply(string text){byte[] body=Encoding.UTF8.GetBytes(text);var value=new byte[5+body.Length];value[0]=0;int n=body.Length;for(int i=4;i>=1;i--){value[i]=(byte)n;n>>=8;}Buffer.BlockCopy(body,0,value,5,body.Length);return value;}
    static string Hex(byte[] value){return BitConverter.ToString(value).Replace("-","");}
    static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}

    internal sealed class FakeDuplex : Stream {
        readonly object gate=new object();
        readonly Queue<byte> input=new Queue<byte>();
        readonly List<byte[]> output=new List<byte[]>();
        readonly SemaphoreSlim changed=new SemaphoreSlim(0);
        public Action<byte[]> OnWrite;
        bool closed;
        public bool Closed{get{lock(gate)return closed;}}
        public int Count{get{lock(gate)return output.Count;}}
        public byte[] Packet(int index){lock(gate)return output[index];}
        public void Incoming(byte[] data){lock(gate){foreach(byte value in data)input.Enqueue(value);}changed.Release();}
        public override async Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token) {
            while(true) {
                lock(gate){if(closed)return 0;if(input.Count>0){buffer[offset]=input.Dequeue();return 1;}}
                await changed.WaitAsync(token).ConfigureAwait(false);
            }
        }
        public override Task WriteAsync(byte[] buffer,int offset,int count,CancellationToken token) {
            token.ThrowIfCancellationRequested();var packet=new byte[count];Buffer.BlockCopy(buffer,offset,packet,0,count);
            lock(gate){if(closed)throw new ObjectDisposedException("FakeDuplex");output.Add(packet);}
            var callback=OnWrite;if(callback!=null)callback(packet);return Task.FromResult(0);
        }
        protected override void Dispose(bool disposing){lock(gate)closed=true;changed.Release();base.Dispose(disposing);}
        public override bool CanRead{get{return true;}}public override bool CanWrite{get{return true;}}public override bool CanSeek{get{return false;}}
        public override long Length{get{throw new NotSupportedException();}}public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
        public override void Flush(){}public override int Read(byte[] b,int o,int c){throw new NotSupportedException();}public override void Write(byte[] b,int o,int c){throw new NotSupportedException();}
        public override long Seek(long offset,SeekOrigin origin){throw new NotSupportedException();}public override void SetLength(long value){throw new NotSupportedException();}
    }
}
