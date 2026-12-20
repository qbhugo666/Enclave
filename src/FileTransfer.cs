using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

enum TransferMediaKind { None, Image, Video }
enum TransferStage { Preparing, Uploading, Complete }

sealed class TransferPlan {
    public readonly string SourcePath,RemoteDirectory,RemotePath;
    public readonly long Length;
    public readonly TransferMediaKind MediaKind;
    public bool IsMedia {get{return MediaKind!=TransferMediaKind.None;}}
    TransferPlan(string source,string directory,string remote,long length,TransferMediaKind media){SourcePath=source;RemoteDirectory=directory;RemotePath=remote;Length=length;MediaKind=media;}
    public static TransferPlan Create(string path){return Create(path,Guid.NewGuid().ToString("N"));}
    internal static TransferPlan Create(string path,string nonce) {
        if(string.IsNullOrWhiteSpace(path))throw new ArgumentException("请选择要传输的文件。");
        if(Directory.Exists(path))throw new ArgumentException("暂不支持传输文件夹，请选择文件。");
        string full;FileInfo source;
        try{full=Path.GetFullPath(path);source=new FileInfo(full);if(!source.Exists)throw new IOException();}
        catch{throw new ArgumentException("文件已不存在或暂时无法读取。");}
        if(!Regex.IsMatch(nonce??"",@"\A[a-f0-9]{32}\z"))throw new ArgumentException("Invalid transfer identifier");
        string extension=Path.GetExtension(source.Name).ToLowerInvariant();
        TransferMediaKind kind=Classify(extension);
        string directory=kind==TransferMediaKind.None?"/sdcard/Download/Enclave/":"/sdcard/DCIM/Enclave/";
        string stem=Utf8Prefix(Path.GetFileNameWithoutExtension(source.Name),120);
        if(stem.Length==0)stem="文件";
        extension=Utf8Prefix(extension,24);
        long length;try{length=source.Length;}catch{throw new ArgumentException("文件已不存在或暂时无法读取。");}
        return new TransferPlan(full,directory,directory+stem+"_"+nonce+extension,length,kind);
    }
    static string Utf8Prefix(string value,int limit) {
        int chars=0,bytes=0;
        while(chars<value.Length){int count=char.IsHighSurrogate(value[chars])&&chars+1<value.Length&&char.IsLowSurrogate(value[chars+1])?2:1;int next=Encoding.UTF8.GetByteCount(value.Substring(chars,count));if(bytes+next>limit)break;bytes+=next;chars+=count;}
        return value.Substring(0,chars);
    }
    static TransferMediaKind Classify(string extension) {
        if(Array.IndexOf(new[]{".jpg",".jpeg",".png",".gif",".webp",".bmp",".heic",".heif",".avif",".tif",".tiff",".dng"},extension)>=0)return TransferMediaKind.Image;
        if(Array.IndexOf(new[]{".mp4",".mov",".mkv",".webm",".avi",".m4v",".3gp",".3g2",".mpeg",".mpg",".ts"},extension)>=0)return TransferMediaKind.Video;
        return TransferMediaKind.None;
    }
}

sealed class TransferProgress {
    public readonly TransferStage Stage;
    public readonly int? Percent;
    public readonly long TotalBytes;
    public TransferProgress(TransferStage stage,int? percent,long total){Stage=stage;Percent=percent;TotalBytes=total;}
}

sealed class TransferResult {
    public bool Uploaded;
    public bool Success {get{return Uploaded;}}
    public string RemotePath,Code,Message;
    public bool MediaNeedsScan;
    internal static TransferResult Failed(string code){return new TransferResult {Code=code,Message=FailureMessage(code)};}
    static string FailureMessage(string code) {
        switch(code){
            case "source_unavailable":return "文件已不存在或暂时无法读取。";
            case "verification_failed":return "手机文件校验未通过，请重新传输。";
            case "source_changed":return "文件已经变化，请重新拖入。";
            case "source_locked":return "文件暂时被占用，请稍后重试。";
            case "destination_exists":return "目标文件已存在，请重新拖入。";
            case "unauthorized":return "请先在手机上允许调试。";
            case "permission_denied":return "手机未允许保存文件，请导出诊断。";
            case "storage_full":return "手机存储空间不足，请清理后重试。";
            case "timeout":return "传输超时，请检查连接后重试。";
            case "offline":case "device_not_found":case "connection_refused":case "network_unreachable":return "手机连接已中断，请重新连接。";
            default:return "文件未传完，请检查连接或导出诊断。";
        }
    }
}

// One call transfers one file. The caller owns the session's serial queue and cancellation.
sealed class FileTransfer {
    internal delegate AdbCommandResult Runner(string arguments,int timeout,Action<string> output,CancellationToken token);
    readonly Runner run;
    readonly Action<string> log;
    public FileTransfer(string adb,Action<string> log=null):this((args,timeout,output,token)=>RunProcess(adb,args,timeout,output,token),log){}
    internal FileTransfer(Runner run,Action<string> log=null){this.run=run;this.log=log;}
    public Task<TransferResult> SendAsync(DeviceTarget target,TransferPlan plan,IProgress<TransferProgress> progress,CancellationToken token) {
        if(target==null||plan==null)throw new ArgumentNullException(target==null?"target":"plan");
        return Task.Run(()=>Send(target,plan,progress,token),token);
    }
    TransferResult Send(DeviceTarget target,TransferPlan plan,IProgress<TransferProgress> progress,CancellationToken token) {
        token.ThrowIfCancellationRequested();bool reserved=false,uploaded=false;
        FileStream source=null;
        try {
            try{source=new FileStream(plan.SourcePath,FileMode.Open,FileAccess.Read,FileShare.Read);}
            catch(FileNotFoundException){return Fail("source_unavailable","prepare");}
            catch(DirectoryNotFoundException){return Fail("source_unavailable","prepare");}
            catch(UnauthorizedAccessException){return Fail("source_unavailable","prepare");}
            catch(IOException error){int code=error.HResult&0xffff;return Fail(code==32||code==33?"source_locked":"source_unavailable","prepare");}
            if(source.Length!=plan.Length)return Fail("source_changed","prepare");
            Report(progress,new TransferProgress(TransferStage.Preparing,null,plan.Length));
            Record("stage=prepare kind="+plan.MediaKind.ToString().ToLowerInvariant()+" bytes="+plan.Length);
            // POSIX noclobber atomically reserves this unique name. Existing files are never replaced.
            string prepare="mkdir -p "+ShellQuote(plan.RemoteDirectory)+" && (set -C; : > "+ShellQuote(plan.RemotePath)+")";
            var prepared=run(target.Selector+" shell "+WindowsQuote(prepare),6000,null,token);
            if(prepared==null||!prepared.Success) {
                string reason=prepared!=null&&((prepared.Error??"")+prepared.Output).IndexOf("File exists",StringComparison.OrdinalIgnoreCase)>=0?"destination_exists":Reason(prepared);
                return Fail(reason,"prepare");
            }
            reserved=true;Report(progress,new TransferProgress(TransferStage.Uploading,null,plan.Length));
            int last=-1;object progressGate=new object();
            Action<string> output=line=>{
                int percent; if(!TryParsePercent(line,out percent))return;
                lock(progressGate){if(percent>last){last=percent;Report(progress,new TransferProgress(TransferStage.Uploading,Math.Min(99,percent),plan.Length));}}
            };
            var pushed=run(target.Selector+" push -a "+WindowsQuote(plan.SourcePath)+" "+WindowsQuote(plan.RemotePath),TimeoutFor(plan.Length),output,token);
            token.ThrowIfCancellationRequested();
            if(pushed==null||!pushed.Success||Regex.IsMatch((pushed.Error??"")+"\n"+pushed.Output,@"(?im)^\s*(?:adb:\s*)?error:"))return Fail(Reason(pushed));
            // ADB push preserves mtime even without -a. New media imports need an explicit
            // import time before scanning, otherwise metadata-free PNGs appear on an old date.
            // Preserve embedded EXIF and ordinary document timestamps.
            string finalize=(plan.IsMedia?"touch -m "+ShellQuote(plan.RemotePath)+" && ":"")+"stat -c %s "+ShellQuote(plan.RemotePath);
            var verified=run(target.Selector+" shell "+WindowsQuote(finalize),6000,null,token);
            token.ThrowIfCancellationRequested();long remoteLength;
            if(verified==null||!verified.Success)return Fail(Reason(verified),"verify");
            if(!long.TryParse((verified.Output??"").Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out remoteLength)||remoteLength!=plan.Length)return Fail("verification_failed","verify");
            Record("stage=verify result=ok import_time="+plan.IsMedia);
            uploaded=true;Report(progress,new TransferProgress(TransferStage.Complete,100,plan.Length));Record("stage=upload result=ok kind="+plan.MediaKind.ToString().ToLowerInvariant()+" bytes="+plan.Length+" media_scan="+plan.IsMedia);
            return new TransferResult {Uploaded=true,RemotePath=plan.RemotePath,MediaNeedsScan=plan.IsMedia,Code="ok",Message="已保存 · "+plan.RemoteDirectory.Substring("/sdcard/".Length).TrimEnd('/')};
        } catch(OperationCanceledException){Record("stage=upload result=cancelled");throw;}
        catch{ return Fail("transfer_failed"); }
        finally {
            if(source!=null)source.Dispose();
            if(reserved&&!uploaded){try{var cleanup=run(target.Selector+" shell "+WindowsQuote("rm -f "+ShellQuote(plan.RemotePath)),2000,null,CancellationToken.None);Record("stage=cleanup result="+(cleanup!=null&&cleanup.Success?"ok":"failed"));}catch{Record("stage=cleanup result=failed");}}
        }
    }
    TransferResult Fail(string code,string stage="upload"){Record("stage="+stage+" result="+code);return TransferResult.Failed(code);}
    void Record(string message){if(log!=null)try{log("TRANSFER "+message);}catch{}}
    static string Reason(AdbCommandResult value){if(value==null)return "transfer_failed";string text=(value.Error+"\n"+value.Output).ToLowerInvariant();if(text.Contains("no space left on device")||text.Contains("not enough space"))return "storage_full";if(text.Contains("read-only file system"))return "permission_denied";return value.Reason=="ok"?"transfer_failed":value.Reason;}
    static void Report(IProgress<TransferProgress> progress,TransferProgress value){if(progress!=null)try{progress.Report(value);}catch{}}
    internal static int TimeoutFor(long bytes){return (int)Math.Min(30L*60*1000,Math.Max(60000,60000+Math.Max(0,bytes)/65536*1000));}
    internal static bool TryParsePercent(string text,out int percent) {
        percent=-1;var match=Regex.Match(text??"",@"^\s*\[\s*(\d{1,3})%\]");int value;
        if(!match.Success||!int.TryParse(match.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out value)||value>100)return false;
        percent=value;return true;
    }
    internal static string ShellQuote(string value){return "'"+value.Replace("'","'\"'\"'")+"'";}
    internal static string WindowsQuote(string value) {
        var quoted=new StringBuilder("\"");int slashes=0;
        foreach(char c in value){if(c=='\\'){slashes++;continue;}if(c=='\"'){quoted.Append('\\',slashes*2+1).Append(c);slashes=0;continue;}quoted.Append('\\',slashes).Append(c);slashes=0;}
        return quoted.Append('\\',slashes*2).Append('"').ToString();
    }
    internal static AdbCommandResult RunProcess(string adb,string args,int timeout,Action<string> output,CancellationToken token) {
        token.ThrowIfCancellationRequested();var result=new AdbCommandResult();
        using(var process=new Process()) {
            Tail stdout=new Tail(),stderr=new Tail();Task readOutput=null,readError=null;
            try {
                process.StartInfo=new ProcessStartInfo(adb,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
                process.Start();
                using(token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch{}})) {
                    readOutput=Pump(process.StandardOutput,stdout,output);readError=Pump(process.StandardError,stderr,output);
                    var watch=Stopwatch.StartNew();
                    while(!process.WaitForExit(Math.Max(1,Math.Min(80,timeout-(int)watch.ElapsedMilliseconds)))){token.ThrowIfCancellationRequested();if(watch.ElapsedMilliseconds>=timeout){result.TimedOut=true;return result;}}
                    token.ThrowIfCancellationRequested();result.ExitCode=process.ExitCode;
                    if(!Task.WaitAll(new[]{readOutput,readError},Math.Max(1,timeout-(int)watch.ElapsedMilliseconds)))result.TimedOut=true;
                    return result;
                }
            } catch(OperationCanceledException){throw;}
            catch{result.StartFailed=readOutput==null;result.ReadFailed=!result.StartFailed;return result;}
            finally {
                try{if(!process.HasExited){process.Kill();process.WaitForExit(200);}}catch{}
                try{if(readOutput!=null&&readError!=null)Task.WaitAll(new[]{readOutput,readError},500);}catch{}
                result.Output=stdout.Snapshot();result.Error=stderr.Snapshot();
            }
        }
    }
    static async Task Pump(StreamReader reader,Tail tail,Action<string> output) {
        var buffer=new char[1024];var line=new StringBuilder();int count;
        while((count=await reader.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))>0) {
            tail.Add(buffer,count);
            for(int i=0;i<count;i++){char c=buffer[i];if(c=='\r'||c=='\n'){if(line.Length>0&&output!=null)output(line.ToString());line.Clear();}else{if(line.Length>=4096)line.Remove(0,2048);line.Append(c);}}
        }
        if(line.Length>0&&output!=null)output(line.ToString());
    }
    sealed class Tail {
        readonly object gate=new object();readonly StringBuilder text=new StringBuilder();
        public void Add(char[] buffer,int count){lock(gate){text.Append(buffer,0,count);if(text.Length>8192)text.Remove(0,text.Length-8192);}}
        public string Snapshot(){lock(gate)return text.ToString();}
    }
}
