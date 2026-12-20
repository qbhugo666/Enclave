using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

// A hidden engine; every visible surface belongs to Enclave.
sealed class IosSession : IDisposable {
    readonly Process process;
    readonly BlockingCollection<string> commands=new BlockingCollection<string>(256);
    readonly ConcurrentQueue<string> events=new ConcurrentQueue<string>();
    readonly Stopwatch startup=Stopwatch.StartNew();
    readonly Task writer;
    Task shutdown;
    volatile bool ready;
    public bool Stopping {get;private set;}
    public bool Faulted {get;private set;}
    public bool Exited {get{return process.HasExited;}}
    public bool Ready {get{return ready;}}
    public bool StartupFailed {get{return !Ready&&startup.Elapsed.TotalSeconds>=30;}}
    public bool TryRead(out string value){return events.TryDequeue(out value);}
    IosSession(Process process,string mode) {
        this.process=process;
        process.OutputDataReceived+=(sender,e)=>{
            if(e.Data==null)return;
            if(e.Data=="READY "+mode)ready=true;
            if(e.Data.Length<=16384&&events.Count<128)events.Enqueue(e.Data);
        };
        process.BeginOutputReadLine();
        writer=Task.Run(()=>{
            try {foreach(string command in commands.GetConsumingEnumerable())process.StandardInput.WriteLine(command);}
            catch(IOException){} catch(InvalidOperationException){}
            finally {try{process.StandardInput.Close();}catch{}}
        });
    }
    public static IosSession Start(string path,ConnectionMode mode,bool dark,IntPtr viewport,string profileDirectory=null) {
        if(!File.Exists(path))throw new FileNotFoundException("iPhone 组件缺失");
        string transport=mode==ConnectionMode.Usb?"usb":"wireless";
        var process=new Process {StartInfo=new ProcessStartInfo(path,"--enclave-host "+transport+" "+(dark?"dark":"light")+" "+viewport.ToInt64()) {
            WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true
        }};
        if(profileDirectory!=null)process.StartInfo.EnvironmentVariables["ENCLAVE_IOS_PROFILE"]=Path.GetFullPath(profileDirectory);
        if(mode==ConnectionMode.Wireless)process.StartInfo.EnvironmentVariables["ENCLAVE_WIRELESS_DISPLAY"]="1";
        try {if(!process.Start())throw new InvalidOperationException("iPhone 组件未启动");return new IosSession(process,transport);}
        catch {process.Dispose();throw;}
    }
    public bool Send(string command) {
        if(Stopping)return false;
        try {if(commands.TryAdd(command))return true;}catch(InvalidOperationException){}
        // Never discard a release and leave the remote mouse held down.
        Faulted=true;Stop();return false;
    }
    public void Stop() {
        if(Stopping)return;Stopping=true;
        string discarded;while(commands.TryTake(out discarded)){}
        commands.CompleteAdding();
    }
    public Task CloseAsync() {
        if(shutdown==null) {
            Stop();
            shutdown=Task.Run(async ()=>{
                try {await writer.ConfigureAwait(false);}
                finally {
                    try {process.WaitForExit();}
                    finally {process.Dispose();commands.Dispose();}
                }
            });
        }
        return shutdown;
    }
    public void Dispose(){CloseAsync();}
}
