using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

enum ConnectionMode { Usb=1, Wireless=2 }
enum PhonePlatform { Android=0, Ios=1 }

// Every operation in a mirror session uses the same immutable ADB selector.
sealed class DeviceTarget {
    public static readonly DeviceTarget Usb=new DeviceTarget("-d",false);
    public readonly string Selector;
    public readonly bool IsWireless;
    DeviceTarget(string selector,bool wireless){Selector=selector;IsWireless=wireless;}
    public static DeviceTarget Serial(string serial,bool wireless) {
        if(!ValidId(serial))throw new ArgumentException("Invalid device selector");
        return new DeviceTarget("-s "+serial,wireless);
    }
    internal static bool ValidId(string value){return !string.IsNullOrEmpty(value) && value!="unknown" && Regex.IsMatch(value,@"\A[A-Za-z0-9_.:-]{1,200}\z");}
}

sealed class AdbCommandResult {
    public string Output="",Error="";
    public int ExitCode=-1;
    public bool TimedOut,StartFailed,ReadFailed;
    public bool Success {get{return !TimedOut && !StartFailed && !ReadFailed && ExitCode==0;}}
    public string Reason {
        get {
            if(TimedOut)return "timeout";
            if(StartFailed)return "start_failed";
            if(ReadFailed)return "io_failed";
            string text=(Error+"\n"+Output).ToLowerInvariant();
            if(text.Contains("unauthorized") || text.Contains("authentication failed") || text.Contains("failed to authenticate"))return "unauthorized";
            if(text.Contains("more than one") || text.Contains("multiple devices"))return "multiple_devices";
            if(text.Contains("offline"))return "offline";
            if(text.Contains("no devices/emulators") || text.Contains("device not found") || text.Contains("device '") && text.Contains("' not found"))return "device_not_found";
            if(text.Contains("permission denied") || text.Contains("access is denied") || text.Contains("10013"))return "permission_denied";
            if(text.Contains("refused") || text.Contains("10061"))return "connection_refused";
            if(text.Contains("unreachable") || text.Contains("10065") || text.Contains("no route"))return "network_unreachable";
            if(text.Contains("timed out") || text.Contains("10060"))return "timeout";
            if(text.Contains("failed to connect") || text.Contains("cannot connect") || text.Contains("unable to connect"))return "connect_failed";
            return Success?"ok":"process_failed";
        }
    }
    internal static AdbCommandResult Legacy(string output){return new AdbCommandResult {Output=output??"",ExitCode=output==null?-1:0};}
}

static class AdbCommand {
    // Run only this request's client, never a Windows shell or kill-server.
    public static string Run(string adb,string args,int timeout,CancellationToken token) {
        var result=RunDetailed(adb,args,timeout,token);return result.Success?result.Output:null;
    }
    public static AdbCommandResult RunDetailed(string adb,string args,int timeout,CancellationToken token,string input=null) {
        token.ThrowIfCancellationRequested();
        using(var process=new Process()) {
            var result=new AdbCommandResult();Task<string> output=null,error=null;
            try {
                process.StartInfo=new ProcessStartInfo(adb,args) {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
                process.StartInfo.RedirectStandardInput=input!=null;
                process.Start();
                output=process.StandardOutput.ReadToEndAsync();error=process.StandardError.ReadToEndAsync();
                if(input!=null){process.StandardInput.WriteLine(input);process.StandardInput.Close();}
                var watch=Stopwatch.StartNew();
                while(!process.WaitForExit(Math.Max(1,Math.Min(80,timeout-(int)watch.ElapsedMilliseconds)))) {
                    token.ThrowIfCancellationRequested();
                    if(watch.ElapsedMilliseconds>=timeout){result.TimedOut=true;return result;}
                }
                token.ThrowIfCancellationRequested();
                result.ExitCode=process.ExitCode;
                int remaining=Math.Max(1,timeout-(int)watch.ElapsedMilliseconds);
                if(!Task.WaitAll(new Task[]{output,error},remaining)){result.TimedOut=true;return result;}
                result.Output=output.Result;result.Error=error.Result;
                return result;
            } catch(OperationCanceledException){throw;}
            catch(Exception errorDetail){result.StartFailed=output==null;result.ReadFailed=!result.StartFailed;result.Error=errorDetail.Message;return result;}
            finally {
                try{if(!process.HasExited){process.Kill();process.WaitForExit(200);}}catch{}
                if(output!=null && output.Status==TaskStatus.RanToCompletion)result.Output=output.Result;
                if(error!=null && error.Status==TaskStatus.RanToCompletion)result.Error=error.Result;
            }
        }
    }
}

sealed class WirelessResult {
    public DeviceTarget Target;
    public string Address,Identity,PairingGuid,Error,Code;
    public bool Retry;
    public bool Success {get{return Target!=null;}}
    public static WirelessResult Failed(string message,bool retry=false,string code="failed"){return new WirelessResult {Error=message,Retry=retry,Code=code};}
}

sealed partial class WirelessConnection {
    readonly Func<string,int,CancellationToken,AdbCommandResult> run;
    readonly Func<string,bool> localNetwork;
    readonly Action<string> log;
    readonly Action<int,CancellationToken> wait;
    readonly Func<string,string,int,CancellationToken,AdbCommandResult> pair;
    public WirelessConnection(string adb):this(adb,null){}
    public WirelessConnection(string adb,Action<string> log):this((args,timeout,token)=>AdbCommand.RunDetailed(adb,args,timeout,token),OnLocalNetwork,log,Wait,
        (address,code,timeout,token)=>AdbCommand.RunDetailed(adb,"pair "+address,timeout,token,code)){}
    internal WirelessConnection(Func<string,int,CancellationToken,string> run,Func<string,bool> localNetwork):this((args,timeout,token)=>AdbCommandResult.Legacy(run(args,timeout,token)),localNetwork,null,Wait){}
    internal WirelessConnection(Func<string,int,CancellationToken,AdbCommandResult> run,Func<string,bool> localNetwork,Action<string> log,Action<int,CancellationToken> wait,
        Func<string,string,int,CancellationToken,AdbCommandResult> pair=null){this.run=run;this.localNetwork=localNetwork;this.log=log;this.wait=wait;this.pair=pair;}
    static void Wait(int milliseconds,CancellationToken token){if(token.WaitHandle.WaitOne(milliseconds))token.ThrowIfCancellationRequested();}
    void Record(string text){if(log!=null){try{log("WIRELESS "+text);}catch{}}}
    static bool ConnectedResponse(string output){return Regex.IsMatch(output??"",@"(?im)^\s*(?:already )?connected to\s+\S+");}
    static string FailureDetail(AdbCommandResult result,string args) {
        string error=Regex.Replace(result.Error??"",@"(?m)^\s*\* daemon[^\r\n]*(?:\r?\n|$)","");
        string detail=string.IsNullOrWhiteSpace(error)?result.Output:error;
        if(string.IsNullOrWhiteSpace(detail))return "";
        // Supply the selector only as redaction context, then discard that line.
        var selector=Regex.Match(args,@"(?:^|\s)-s\s+(\S+)");
        string context=selector.Success?"device serial: "+selector.Groups[1].Value+"\n":"";
        detail=DiagnosticReport.Redact(context+detail);
        if(context.Length>0){int newline=detail.IndexOf('\n');detail=newline<0?"":detail.Substring(newline+1);}
        // Errors may quote the whole request. Retain its reason, not the command.
        if(!string.IsNullOrEmpty(args))detail=Regex.Replace(detail,Regex.Escape(DiagnosticReport.Redact(args)),"[命令已隐藏]",RegexOptions.IgnoreCase);
        detail=Regex.Replace(detail,@"\s+"," ").Trim();
        return detail.Length>512?detail.Substring(0,511)+"…":detail;
    }
    AdbCommandResult Request(string step,string args,int timeout,CancellationToken token,bool includeDetail=true) {
        token.ThrowIfCancellationRequested();
        var watch=Stopwatch.StartNew();
        try {
            var result=run(args,timeout,token)??AdbCommandResult.Legacy(null);
            token.ThrowIfCancellationRequested();
            string reason=result.Reason;
            if(step=="connect" && result.Success && reason=="ok" && !ConnectedResponse(result.Output))reason="connect_response_failed";
            Record("step="+step+" result="+reason+" exit="+result.ExitCode+" elapsed_ms="+watch.ElapsedMilliseconds);
            if(includeDetail&&(!result.Success || reason!="ok")) {
                string detail=FailureDetail(result,args);
                if(detail.Length>0)Record("step="+step+" detail="+detail);
            }
            return result;
        } catch(OperationCanceledException){Record("step="+step+" result=cancelled elapsed_ms="+watch.ElapsedMilliseconds);throw;}
    }
    internal static bool HasSaved(string address,string identity,string pairingGuid=null){
        return ValidIdentity(identity)&&(ValidPairingGuid(pairingGuid)||ValidAddress(address));
    }
    static bool ValidIdentity(string value){return DeviceTarget.ValidId(value) && !value.Equals("null",StringComparison.OrdinalIgnoreCase) && !value.Equals("undefined",StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(value,@"\A0+\z");}
    internal static bool ValidAddress(string value){return value!=null && value.EndsWith(":5555",StringComparison.Ordinal) && PrivateIpv4(value.Substring(0,value.Length-5))!=null;}
    internal static IPAddress PrivateIpv4(string value) {
        if(value==null || !Regex.IsMatch(value,@"\A\d{1,3}(?:\.\d{1,3}){3}\z"))return null;
        IPAddress ip;if(!IPAddress.TryParse(value,out ip) || ip.AddressFamily!=AddressFamily.InterNetwork || ip.ToString()!=value)return null;
        byte[] b=ip.GetAddressBytes();
        return b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31) || (b[0]==192 && b[1]==168)?ip:null;
    }
    internal static string WifiAddress(string output) {
        foreach(Match match in Regex.Matches(output??"",@"(?m)^\d+:\s+(?:wlan|wifi)\d+(?:@[^\s]+)?\s+inet\s+(\d+\.\d+\.\d+\.\d+)/"))
            if(PrivateIpv4(match.Groups[1].Value)!=null)return match.Groups[1].Value;
        return null;
    }
    static bool OnLocalNetwork(string address) {
        IPAddress ip=PrivateIpv4(address);if(ip==null)return false;
        try {
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()) {
                if(adapter.OperationalStatus!=OperationalStatus.Up || adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                foreach(var local in adapter.GetIPProperties().UnicastAddresses) {
                    if(local.Address.AddressFamily!=AddressFamily.InterNetwork || local.IPv4Mask==null)continue;
                    byte[] a=local.Address.GetAddressBytes(),b=ip.GetAddressBytes(),m=local.IPv4Mask.GetAddressBytes();
                    bool same=true,hasMask=false;
                    for(int i=0;i<4;i++){same&=(a[i]&m[i])==(b[i]&m[i]);hasMask|=m[i]!=0;}
                    if(same && hasMask)return true;
                }
            }
        } catch{}
        return false;
    }
    string ReadId(DeviceTarget target,string expected,CancellationToken token,int timeout) {
        string first=null;
        foreach(string property in new[]{"ro.serialno","ro.boot.serialno"}) {
            var response=Request(property=="ro.serialno"?"identity_serial":"identity_boot_serial",target.Selector+" shell getprop "+property,timeout,token);
            string value=response.Success?response.Output.Trim():null;
            if(!ValidIdentity(value))continue;
            if(expected==null || value==expected)return value;
            if(first==null)first=value;
        }
        return first;
    }
    public WirelessResult SetupOrConnect(string savedAddress,string savedIdentity,CancellationToken token,string pairingGuid=null) {
        token.ThrowIfCancellationRequested();
        WirelessResult previous=null;
        if(HasSaved(savedAddress,savedIdentity,pairingGuid)) {
            previous=ConnectSaved(savedAddress,savedIdentity,token,pairingGuid);
            // A paired TLS phone is repaired by pairing again, not by enabling legacy TCP.
            if(previous.Success||ValidPairingGuid(pairingGuid))return previous;
        }
        return SetupWithUsb(savedIdentity,previous,token);
    }
    WirelessResult SetupWithUsb(string savedIdentity,WirelessResult previous,CancellationToken token) {
        var usbProbe=Request("usb_probe","-d get-serialno",2000,token);
        string serial=usbProbe.Success?usbProbe.Output.Trim():null;
        if(!DeviceTarget.ValidId(serial)) {
            if(previous!=null)return previous;
            if(usbProbe.Reason=="multiple_devices")return WirelessResult.Failed("检测到多台 USB 设备。\n请只连接要设置的手机。",false,"multiple_devices");
            if(usbProbe.Reason=="unauthorized")return WirelessResult.Failed("请在手机上允许这台电脑进行 USB 调试，再试一次。",false,"unauthorized");
            return SetupRequired();
        }
        var usb=DeviceTarget.Serial(serial,false);
        var wifi=Request("wifi_address",usb.Selector+" shell ip -o -4 addr show",2000,token);
        string ip=wifi.Success?WifiAddress(wifi.Output):null;
        if(ip==null)return WirelessResult.Failed(wifi.Success?"请先让手机连上 Wi-Fi。":"无法读取手机网络状态。\n请检查手机上的调试授权。",false,wifi.Success?"wifi_address_missing":wifi.Reason);
        if(!localNetwork(ip)){Record("step=local_network result=different_subnet");return WirelessResult.Failed("请将手机和电脑连到同一 Wi-Fi。",false,"different_subnet");}
        string identity=ReadId(usb,previous==null?null:savedIdentity,token,2000);
        if(identity==null)return WirelessResult.Failed("无法确认手机。\n请检查手机上的调试授权。",false,"identity_unavailable");
        if(previous!=null&&!string.Equals(identity,savedIdentity,StringComparison.Ordinal))
            return WirelessResult.Failed("当前插线的是另一台手机。请重新设置无线连接。",false,"identity_mismatch");
        string address=ip+":5555";
        // Reuse a listening transport instead of restarting adbd on every selection.
        var port=Request("tcp_port",usb.Selector+" shell getprop service.adb.tcp.port",2000,token);
        if(!port.Success || port.Output.Trim()!="5555") {
            var enabled=Request("enable_tcpip",usb.Selector+" tcpip 5555",4000,token);
            if(!enabled.Success || enabled.Reason!="ok")
                return WirelessResult.Failed("无线设置未完成。\n请保持数据线连接后重试。",false,enabled.Reason);
        }
        WirelessResult result=null;
        var settle=Stopwatch.StartNew();int[] delays={250,500,1000,1500,2000,2000,2000};
        for(int attempt=0;attempt<8 && settle.ElapsedMilliseconds<12000;attempt++) {
            token.ThrowIfCancellationRequested();
            int budget=Math.Max(1,12000-(int)settle.ElapsedMilliseconds);
            result=ConnectSavedCore(address,identity,token,Math.Min(2000,budget),1500,budget);
            if(result.Success || !result.Retry)return result;
            if(attempt<delays.Length) {
                int delay=Math.Min(delays[attempt],Math.Max(0,12000-(int)settle.ElapsedMilliseconds));
                Record("step=adbd_settle result=retry attempt="+(attempt+1)+" delay_ms="+delay);
                wait(delay,token);
            }
        }
        return result;
    }
    public WirelessResult ConnectAtStartup(string address,string identity,CancellationToken token,string pairingGuid) {
        var result=ConnectSaved(address,identity,token,pairingGuid);
        if(result.Success||!result.Retry||ValidPairingGuid(pairingGuid))return result;
        Record("step=startup_wireless result=retry");
        wait(700,token);
        result=ConnectSaved(address,identity,token,pairingGuid);
        if(result.Success||!result.Retry)return result;
        return SetupWithUsb(identity,result,token);
    }
    public WirelessResult ConnectSaved(string address,string identity,CancellationToken token,string pairingGuid=null) {
        token.ThrowIfCancellationRequested();
        if(!HasSaved(address,identity,pairingGuid))return SetupRequired();
        if(ValidPairingGuid(pairingGuid))return ConnectPaired(pairingGuid,identity,token,false);
        var result=ConnectSavedCore(address,identity,token,3000,2000);
        if(result.Success||result.Code=="unauthorized")return result;
        return RecoverLegacy(address,identity,result,token);
    }
    WirelessResult ConnectSavedCore(string address,string identity,CancellationToken token,int connectTimeout,int identityTimeout,int budget=int.MaxValue) {
        token.ThrowIfCancellationRequested();
        var elapsed=Stopwatch.StartNew();
        if(!ValidAddress(address)||!ValidIdentity(identity))return SetupRequired();
        string ip=address.Substring(0,address.Length-5);
        if(!localNetwork(ip)){Record("step=local_network result=different_subnet");return WirelessResult.Failed("请将手机和电脑连到同一 Wi-Fi。",true,"different_subnet");}
        var target=DeviceTarget.Serial(address,true);
        var connection=Request("connect","connect "+address,connectTimeout,token);
        bool accepted=connection.Success && ConnectedResponse(connection.Output);
        if(!accepted) {
            string reason=connection.Reason=="ok"?"connect_response_failed":connection.Reason;
            Record("step=connect_response result="+reason);
            string message=reason=="unauthorized"?"请在手机上允许这台电脑调试，再重试。":reason=="connection_refused"?"旧式无线连接未就绪。可插线后重试。":"手机的无线连接未响应，请重试。";
            return WirelessResult.Failed(message,reason!="unauthorized",reason);
        }
        int remaining=budget-(int)elapsed.ElapsedMilliseconds;
        if(remaining<=0)return WirelessResult.Failed("手机无线调试仍在启动。\n请保持数据线连接后重试。",true,"timeout");
        string actual=ReadId(target,identity,token,Math.Max(1,Math.Min(identityTimeout,remaining/2)));
        if(actual==null)return WirelessResult.Failed("暂时无法确认手机。\n请解锁手机，再试无线连接。",true,"identity_unavailable");
        if(actual!=identity){Record("step=verify_identity result=mismatch");return WirelessResult.Failed("设备与保存的记录不一致，请重新设置无线连接。",false,"identity_mismatch");}
        Record("step=verify_identity result=ok");
        return new WirelessResult {Target=target,Address=address,Identity=identity};
    }
}
