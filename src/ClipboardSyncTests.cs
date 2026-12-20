using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class ClipboardSyncTests {
    static void Assert(bool condition,string error){if(!condition)throw new Exception(error);}
    internal static byte[] Reply(string text){byte[] bytes=Encoding.UTF8.GetBytes(text),packet=new byte[5+bytes.Length];for(int i=0;i<4;i++)packet[4-i]=(byte)(bytes.Length>>(8*i));Buffer.BlockCopy(bytes,0,packet,5,bytes.Length);return packet;}
    static void Ack(ScrcpyControlSessionTests.FakeDuplex wire,byte[] packet){if(packet[0]!=9)return;byte[] ack=new byte[9];ack[0]=1;Buffer.BlockCopy(packet,1,ack,1,8);wire.Incoming(ack);}
    static void Until(Func<bool> done){var end=DateTime.UtcNow.AddSeconds(3);while(!done()&&DateTime.UtcNow<end){Application.DoEvents();Thread.Sleep(5);}Assert(done(),"Clipboard test timed out");}
    public static void Run() {
        Assert(ScrcpyControlSession.ServerOptions("1234abcd",true).Contains("clipboard_autosync=true"),"Event server not enabled");
        Assert(ScrcpyControlSession.ServerOptions("1234abcd").Contains("clipboard_autosync=false"),"Manual control contract changed");
        var wire=new ScrcpyControlSessionTests.FakeDuplex();wire.OnWrite=p=>Ack(wire,p);
        var queued=new ConcurrentQueue<Action>();uint sequence=1;string local="old local";int writes=0;
        using(var control=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(wire)),500))
        using(var sync=new ClipboardSync(control,a=>queued.Enqueue(a),()=>sequence,()=>local,t=>{local=t;sequence++;writes++;},t=>{})) {
            sync.Tick();Until(()=>control.IsConnected);Assert(wire.Count==0,"Enabling sync transmitted old clipboard");
            local="验证码123456 中文😀";sequence++;sync.LocalChanged();Until(()=>wire.Count==1);Until(()=>queued.IsEmpty);Application.DoEvents();
            Assert(wire.Packet(0)[9]==0&&Encoding.UTF8.GetString(wire.Packet(0),14,wire.Packet(0).Length-14)==local,"Automatic copy injected paste or changed text");
            wire.Incoming(Reply("phone copy"));Until(()=>!queued.IsEmpty);Action action;while(queued.TryDequeue(out action))action();
            Assert(local=="phone copy"&&writes==1,"Phone copy not applied");
            sync.LocalChanged();Application.DoEvents();int count=wire.Count;Thread.Sleep(20);Application.DoEvents();Assert(wire.Count==count,"Windows echo was sent back");
            wire.Incoming(Reply("phone first"));wire.Incoming(Reply("phone latest"));Until(()=>queued.Count==2);while(queued.TryDequeue(out action))action();Assert(local=="phone latest","Newest phone event lost behind own Windows sequence update");
            wire.Incoming(Reply("stale phone"));Until(()=>!queued.IsEmpty);local="new local";sequence++;sync.LocalChanged();while(queued.TryDequeue(out action))action();Assert(local=="new local","Delayed phone callback overwrote newer local copy");
            Until(()=>wire.Count>=count+1);Application.DoEvents();
            wire.Incoming(Reply("late after disable"));Until(()=>!queued.IsEmpty);sync.Dispose();while(queued.TryDequeue(out action))action();Assert(local=="new local"&&wire.Closed,"Disabled sync accepted old events or leaked channel");
        }
        var busyWire=new ScrcpyControlSessionTests.FakeDuplex();
        using(var control=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(busyWire)),1500))
        using(var sync=new ClipboardSync(control,a=>queued.Enqueue(a),()=>sequence,()=>local,t=>{local=t;sequence++;},t=>{})) {
            local="first";sequence++;sync.LocalChanged();Until(()=>busyWire.Count==1);
            local="second";sequence++;sync.LocalChanged();local="last";sequence++;sync.LocalChanged();
            Ack(busyWire,busyWire.Packet(0));Until(()=>busyWire.Count==2);
            Assert(Encoding.UTF8.GetString(busyWire.Packet(1),14,busyWire.Packet(1).Length-14)=="last","Pending copies not coalesced");
            busyWire.Incoming(Reply("newer phone"));Until(()=>!queued.IsEmpty);Action action;while(queued.TryDequeue(out action))action();
            Ack(busyWire,busyWire.Packet(1));Until(()=>busyWire.Count==3);
            Assert(Encoding.UTF8.GetString(busyWire.Packet(2),14,busyWire.Packet(2).Length-14)=="newer phone","In-flight local copy overrode newer phone copy");Ack(busyWire,busyWire.Packet(2));
        }
        Assert(!ClipboardSync.Supported(null)&&!ClipboardSync.Supported("")&&!ClipboardSync.Supported(new string('中',100000))&&!ClipboardSync.Supported("\uD800"),"Unsupported clipboard content accepted");
        OwnPasteEcho();CursorRegression();
        Console.WriteLine("PASS: clipboard event protocol/no-paste, no startup overwrite, bidirectional text, echo suppression, delayed callbacks, coalescing, disable and cursor inheritance.");
    }
    static void OwnPasteEcho() {
        var wire=new ScrcpyControlSessionTests.FakeDuplex();int events=0;
        wire.OnWrite=p=>{if(p[0]==9){wire.Incoming(Reply("internal IME"));Ack(wire,p);}};
        using(var session=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(wire)),500)) {
            session.ClipboardChanged+=t=>Interlocked.Increment(ref events);
            var task=session.PasteTextAsync("internal IME");Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            Assert(events==0,"Own IME clipboard notification leaked to sync");
            wire.Incoming(Reply("internal IME"));Until(()=>events==1); // one echo only; a new identical user copy must work
        }
    }
    static void CursorRegression() {
        string dir=Path.Combine(Path.GetTempPath(),"Enclave-cursor-"+Guid.NewGuid().ToString("N"));
        using(var host=new MainWindow(dir)) {
            typeof(Control).GetMethod("OnMouseMove",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(host,new object[]{new MouseEventArgs(MouseButtons.None,0,10,10,0)});
            var video=(Control)typeof(MainWindow).GetField("video",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(host);
            Assert(host.Cursor==Cursors.Default&&video.Cursor==Cursors.Arrow,"Idle host move leaks SizeAll into phone surface");
            host.Cursor=Cursors.SizeAll;Assert(video.Cursor==Cursors.Arrow,"Phone inherits host resize/move cursor");
        }
        if(Directory.Exists(dir)){foreach(var f in Directory.GetFiles(dir))File.Delete(f);Directory.Delete(dir);}
    }
}
