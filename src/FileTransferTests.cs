using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class FileTransferTests {
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string command,out int count);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
    sealed class Progress : IProgress<TransferProgress> {public readonly List<TransferProgress> Values=new List<TransferProgress>();public void Report(TransferProgress item){Values.Add(item);}}
    public static void Run() {
        string directory=Path.Combine(Path.GetTempPath(),"Enclave-transfer-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        try {
            string image=Path.Combine(directory,"照片 ' & 你好.PNG"),document=Path.Combine(directory,"安装包.apk"),largeName=Path.Combine(directory,new string('照',90)+".jpg");
            File.WriteAllText(image,"synthetic image bytes",Encoding.UTF8);File.WriteAllText(document,"synthetic APK bytes",Encoding.UTF8);File.WriteAllText(largeName,"long name",Encoding.UTF8);
            var plan=TransferPlan.Create(image);var other=TransferPlan.Create(image);
            Assert(plan.IsMedia&&plan.MediaKind==TransferMediaKind.Image&&plan.RemoteDirectory=="/sdcard/DCIM/Enclave/","Image was not routed to a media directory");
            Assert(plan.RemotePath!=other.RemotePath&&plan.RemotePath.EndsWith(".png"),"Repeated drops reuse the same remote file");
            Assert(!TransferPlan.Create(document).IsMedia&&TransferPlan.Create(document).RemoteDirectory=="/sdcard/Download/Enclave/","APK must remain an ordinary downloaded file");
            Assert(Encoding.UTF8.GetByteCount(Path.GetFileName(TransferPlan.Create(largeName).RemotePath))<=255,"Unicode remote basename exceeds Android filesystem limits");
            bool rejected=false;try{TransferPlan.Create(directory);}catch(ArgumentException){rejected=true;}Assert(rejected,"Directory drop is not rejected");
            QuoteRoundTrip();ImportFinalization(plan,TransferPlan.Create(document));SuccessfulTransfer(plan);FailedAndCancelled(plan);
            File.AppendAllText(image,"changed");int calls=0;
            var changed=new FileTransfer((a,t,o,c)=>{calls++;return AdbCommandResult.Legacy("");}).SendAsync(DeviceTarget.Usb,plan,null,CancellationToken.None).GetAwaiter().GetResult();
            Assert(!changed.Success&&changed.Code=="source_changed"&&calls==0,"Changed source was uploaded using a stale plan");
            NativeProcessChecks();
        } finally {foreach(string file in Directory.GetFiles(directory))File.Delete(file);Directory.Delete(directory);}
        Console.WriteLine("PASS: file/media routing, no-overwrite reservation, Unicode argument quoting, real progress, cancellation/cleanup and bounded transfer clients.");
    }
    static void SuccessfulTransfer(TransferPlan plan) {
        var calls=new List<string>();var events=new List<string>();var progress=new Progress();bool protectedSource=false;
        var transfer=new FileTransfer((args,timeout,output,token)=>{
            calls.Add(args);token.ThrowIfCancellationRequested();
            if(args.Contains(" push -a ")) {
                try{using(var writer=new FileStream(plan.SourcePath,FileMode.Open,FileAccess.Write)) {}}catch(IOException){protectedSource=true;}
                output("[  7%] ignored filename");output("[ 50%] ignored filename");output("[ 35%] ignored stale progress");output("[100%] ignored filename");
                return AdbCommandResult.Legacy("1 file pushed");
            }
            return AdbCommandResult.Legacy(args.Contains("stat -c")?plan.Length.ToString():"");
        },events.Add);
        var result=transfer.SendAsync(DeviceTarget.Serial("192.168.50.20:5555",true),plan,progress,CancellationToken.None).GetAwaiter().GetResult();
        Assert(result.Success&&result.MediaNeedsScan&&result.RemotePath==plan.RemotePath&&result.Message=="已保存 · DCIM/Enclave","Upload success was confused with gallery confirmation");
        Assert(calls.Count==3&&calls[2].Contains("touch -m")&&calls[2].Contains("stat -c")&&calls[0].Contains("set -C")&&calls[0].Contains("mkdir -p")&&calls[1].Contains("push -a")&&!calls[1].Contains(" install "),"Transfer did not reserve before push or installed an APK");
        Assert(protectedSource,"Source was not opened read-only while the client copied it");
        int previous=-1;foreach(var item in progress.Values){if(item.Percent.HasValue){Assert(item.Percent.Value>=previous,"Reported progress went backwards");if(item.Stage!=TransferStage.Complete)Assert(item.Percent.Value<100,"Upload reached 100 before client success");previous=item.Percent.Value;}}
        Assert(progress.Values[0].Percent==null&&progress.Values[progress.Values.Count-1].Stage==TransferStage.Complete&&previous==100,"Unknown progress or completion is incorrect");
        string log=string.Join("\n",events.ToArray());Assert(!log.Contains(plan.SourcePath)&&!log.Contains(Path.GetFileName(plan.SourcePath))&&!log.Contains("192.168.50.20"),"Transfer log exposed a filename/path/device address");
        int percent;Assert(FileTransfer.TryParsePercent("[ 98%] path",out percent)&&percent==98&&!FileTransfer.TryParsePercent("some-file-[42%].jpg: pushed",out percent)&&!FileTransfer.TryParsePercent("[900%]",out percent),"Only actual bounded ADB progress should be parsed");
        Assert(FileTransfer.TimeoutFor(long.MaxValue)<=30*60*1000&&FileTransfer.TimeoutFor(0)>=60000,"Transfer deadline is unbounded or too short for a normal copy");
    }
    static void FailedAndCancelled(TransferPlan plan) {
        int calls=0;var collision=new FileTransfer((a,t,o,c)=>{calls++;return new AdbCommandResult {ExitCode=1,Error="File exists"};}).SendAsync(DeviceTarget.Usb,plan,null,CancellationToken.None).GetAwaiter().GetResult();
        Assert(!collision.Success&&collision.Code=="destination_exists"&&calls==1,"Destination collision overwrote or deleted an existing file");
        var commands=new List<string>();
        var failed=new FileTransfer((a,t,o,c)=>{commands.Add(a);return a.Contains(" push ")?new AdbCommandResult {TimedOut=true}:AdbCommandResult.Legacy("");}).SendAsync(DeviceTarget.Usb,plan,null,CancellationToken.None).GetAwaiter().GetResult();
        string uniqueTail=plan.RemotePath.Substring(plan.RemotePath.LastIndexOf('_')+1);
        Assert(!failed.Success&&failed.Code=="timeout"&&commands.Count==3&&commands[2].Contains("rm -f")&&commands[2].Contains(plan.RemoteDirectory)&&commands[2].Contains(uniqueTail),"Failed upload did not clean only its reserved destination");
        var full=new FileTransfer((a,t,o,c)=>a.Contains(" push ")?new AdbCommandResult {ExitCode=1,Error="adb: error: No space left on device"}:AdbCommandResult.Legacy("")).SendAsync(DeviceTarget.Usb,plan,null,CancellationToken.None).GetAwaiter().GetResult();
        Assert(!full.Success&&full.Code=="storage_full"&&full.Message.Contains("存储空间"),"Phone storage exhaustion was not distinguished");
        using(var cancellation=new CancellationTokenSource()) {
            commands.Clear();bool cancelled=false,cleanupNotCancelled=false;
            var transfer=new FileTransfer((a,t,o,c)=>{commands.Add(a);if(a.Contains(" push ")){cancellation.Cancel();c.ThrowIfCancellationRequested();}if(a.Contains("rm -f"))cleanupNotCancelled=!c.CanBeCanceled;return AdbCommandResult.Legacy("");});
            try{transfer.SendAsync(DeviceTarget.Usb,plan,null,cancellation.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled&&cleanupNotCancelled&&commands.Count==3,"Cancelled transfer did not stop or clean its own partial file");
            calls=0;try{new FileTransfer((a,t,o,c)=>{calls++;return AdbCommandResult.Legacy("");}).SendAsync(DeviceTarget.Usb,plan,null,cancellation.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){}
            Assert(calls==0,"Pre-cancelled transfer started an ADB client");
        }
    }
    static void ImportFinalization(TransferPlan media,TransferPlan document) {
        foreach(var plan in new[]{media,document}) {
            bool finalized=false;
            var result=new FileTransfer((a,t,o,c)=>{
                if(a.Contains("stat -c")){finalized=true;Assert(a.Contains("touch -m")==plan.IsMedia,"Only media imports use current time");return AdbCommandResult.Legacy(plan.Length.ToString());}
                return AdbCommandResult.Legacy("");
            }).SendAsync(DeviceTarget.Serial("synthetic-device",false),plan,null,CancellationToken.None).GetAwaiter().GetResult();
            Assert(finalized&&result.Success&&result.Message.Contains(plan.IsMedia?"DCIM/Enclave":"Download/Enclave"),"Success omitted destination verification/location");
        }
        foreach(string size in new[]{"", "not a size", (media.Length+1).ToString()}) {
            bool cleaned=false;var progress=new Progress();
            var result=new FileTransfer((a,t,o,c)=>{if(a.Contains("rm -f"))cleaned=true;return AdbCommandResult.Legacy(a.Contains("stat -c")?size:"");}).SendAsync(DeviceTarget.Usb,media,progress,CancellationToken.None).GetAwaiter().GetResult();
            Assert(!result.Success&&result.Code=="verification_failed"&&cleaned,"Unverified/truncated upload reported success or leaked its owned file");
            foreach(var e in progress.Values)Assert(e.Stage!=TransferStage.Complete,"Verification failure reported completion");
        }
        foreach(bool cancel in new[]{false,true})using(var cancellation=new CancellationTokenSource()) {
            bool cleaned=false,cancelled=false;TransferResult result=null;
            var transfer=new FileTransfer((a,t,o,c)=>{
                if(a.Contains("stat -c")){if(cancel){cancellation.Cancel();c.ThrowIfCancellationRequested();}return new AdbCommandResult {TimedOut=true};}
                if(a.Contains("rm -f"))cleaned=!c.CanBeCanceled;
                return AdbCommandResult.Legacy("");
            });
            try{result=transfer.SendAsync(DeviceTarget.Usb,media,null,cancellation.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){cancelled=true;}
            Assert(cleaned&&(cancel?cancelled:result!=null&&!result.Success),"Finalization failure/cancellation escaped cleanup");
        }
    }
    static void QuoteRoundTrip() {
        foreach(string value in new[]{@"C:\ordinary.txt",@"C:\图片 空格\你好.jpg","has\"quote",@"C:\ends-with-space and slash\",""}) {
            int count;IntPtr parsed=CommandLineToArgvW("probe.exe "+FileTransfer.WindowsQuote(value),out count);
            try{Assert(parsed!=IntPtr.Zero&&count==2&&Marshal.PtrToStringUni(Marshal.ReadIntPtr(parsed,IntPtr.Size))==value,"Windows argument quoting did not round trip");}finally{if(parsed!=IntPtr.Zero)LocalFree(parsed);}
        }
        Assert(FileTransfer.ShellQuote("a'b & $c")=="'a'\"'\"'b & $c'","POSIX filename quoting is not literal");
    }
    static void NativeProcessChecks() {
        string command=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"cmd.exe");
        int progress=-1;var result=FileTransfer.RunProcess(command,"/d /c \"echo [ 37%] native progress & echo native error 1>&2 & exit /b 7\"",3000,line=>{int value;if(FileTransfer.TryParsePercent(line,out value))progress=value;},CancellationToken.None);
        Assert(result.ExitCode==7&&result.Output.Contains("native progress")&&result.Error.Contains("native error")&&progress==37,"Real child streams/exit/progress were lost");
        string powershell=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe");
        result=FileTransfer.RunProcess(powershell,"-NoProfile -NonInteractive -Command "+FileTransfer.WindowsQuote("[Console]::Out.Write(('x'*30000));[Console]::Error.Write(('y'*30000))"),5000,null,CancellationToken.None);
        Assert(result.Success&&result.Output.Length<=8192&&result.Error.Length<=8192,"Transfer output capture is unbounded");
        var watch=Stopwatch.StartNew();result=FileTransfer.RunProcess(powershell,"-NoProfile -NonInteractive -Command Start-Sleep -Seconds 5",200,null,CancellationToken.None);
        Assert(result.TimedOut&&watch.ElapsedMilliseconds<2000,"Transfer client timeout was not bounded");
        using(var cancellation=new CancellationTokenSource(120)) {
            bool cancelled=false;watch.Restart();try{FileTransfer.RunProcess(powershell,"-NoProfile -NonInteractive -Command Start-Sleep -Seconds 5",3000,null,cancellation.Token);}catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled&&watch.ElapsedMilliseconds<2000,"Live transfer client ignored cancellation");
        }
    }
    static void Assert(bool value,string message){if(!value)throw new Exception(message);}
}
