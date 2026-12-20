using System;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Threading;

enum DisplayState { Unknown, Awake, Asleep }
sealed class DeviceState {
    public DisplayState Display;
    public static DeviceState Parse(string text) {
        var result=new DeviceState();
        var wake=Regex.Match(text??"",@"(?m)^\s*mWakefulness=(Awake|Asleep|Dozing|Dreaming)\s*$");
        if(wake.Success) result.Display=(wake.Groups[1].Value=="Awake" || wake.Groups[1].Value=="Dreaming")?DisplayState.Awake:DisplayState.Asleep;
        return result;
    }
}

// One shell transport for the lifetime of a connected mirror. It is not a daemon.
// A bounded request/response frame keeps old or partial output out of the next query.
sealed class DeviceStateSession : IDisposable {
    const string Begin="__FDK_STATE_BEGIN__",End="__FDK_STATE_END__";
    const string Query="echo "+Begin+"; dumpsys power | grep -m1 mWakefulness=; echo "+End;
    readonly string adb;
    readonly DeviceTarget target;
    readonly object processGate=new object(),queryGate=new object();
    Process process;
    bool disposed;
    public DeviceStateSession(string adb,DeviceTarget target=null){this.adb=adb;this.target=target??DeviceTarget.Usb;}
    public DeviceState ReadState() {
        lock(queryGate) {
            Process active=null;
            try {
                lock(processGate) {
                    if(disposed)return new DeviceState();
                    if(process==null) {
                        var created=new Process();
                        created.StartInfo=new ProcessStartInfo(adb,target.Selector+" shell -T") {
                            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
                        };
                        try {created.Start();created.ErrorDataReceived+=(s,e)=>{};created.BeginErrorReadLine();process=created;}
                        catch {try{if(!created.HasExited)created.Kill();}catch{} created.Dispose();throw;}
                    }
                    active=process;
                }
                var elapsed=Stopwatch.StartNew();
                active.StandardInput.WriteLine(Query);active.StandardInput.Flush();
                var frame=new StateResponseFrame();
                while(elapsed.ElapsedMilliseconds<1500) {
                    var line=active.StandardOutput.ReadLineAsync();
                    int remaining=Math.Max(1,1500-(int)elapsed.ElapsedMilliseconds);
                    if(!line.Wait(remaining) || line.Result==null)break;
                    if(frame.Push(line.Result))return frame.State;
                }
            } catch { /* A timeout, closed pipe or disconnected device is Unknown. */ }
            CloseProcess(active);
            return new DeviceState();
        }
    }
    void CloseProcess(Process expected) {
        lock(processGate) {
            if(expected==null || process!=expected)return;
            process=null;
            // Close only this app's client; never kill the shared ADB server.
            try {expected.StandardInput.Close();}catch{}
            try {if(!expected.HasExited)expected.Kill();}catch{}
            expected.Dispose();
        }
    }
    public void Dispose() {
        lock(processGate){disposed=true;CloseProcess(process);}
    }
    internal sealed class StateResponseFrame {
        readonly StringBuilder text=new StringBuilder();
        bool started;
        public DeviceState State {get;private set;}
        public bool Push(string line) {
            if(line==Begin){started=true;text.Clear();return false;}
            if(!started)return false;
            if(line==End){State=DeviceState.Parse(text.ToString());return true;}
            // Only a handful of fields are expected. Bound unexpected shell output.
            if(text.Length+line.Length<2048)text.AppendLine(line);
            return false;
        }
    }
}

static class DeviceCommands {
    public static PhoneCorners ReadCorners(string adb,DeviceTarget target,CancellationToken token){try{return PhoneCorners.Parse(AdbCommand.Run(adb,target.Selector+" shell dumpsys window displays",3000,token));}catch{return null;}}
    // Fixed commands only. No device output is persisted or submitted to a shell on Windows.
    public static bool Wake(string adb,DeviceTarget target,CancellationToken token) {
        try{return AdbCommand.Run(adb,target.Selector+" shell input keyevent 224",3000,token)!=null;}
        catch(OperationCanceledException){return false;}
    }
}
