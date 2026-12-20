using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;

sealed partial class WirelessConnection {
    const string PairingService="_adb-tls-connect._tcp";
    const string PairingCodeService="_adb-tls-pairing._tcp";
    const string LegacyService="_adb._tcp";
    const int DiscoveryLimit=12*1024;
    static readonly Regex PairReply=new Regex(@"(?m)^(?:Enter pairing code: )?Successfully paired to (\S+) \[guid=([^\]\s]+)\]\r?$",RegexOptions.CultureInvariant);

    static WirelessResult SetupRequired() {
        return WirelessResult.Failed("请连接数据线，并在手机上允许 USB 调试。",false,"setup_required");
    }
    internal static bool ValidPairingGuid(string value) {
        return value!=null && Regex.IsMatch(value,@"\Aadb-[A-Za-z0-9_-]{1,59}\z",RegexOptions.CultureInvariant);
    }
    internal static bool ValidPairingAddress(string endpoint) {
        string ip;
        return TryEndpoint(endpoint,out ip);
    }
    internal static bool ValidPairingCode(string input) {
        return input!=null && Regex.IsMatch(input,@"\A[0-9]{6}\z",RegexOptions.CultureInvariant);
    }
    static bool TryEndpoint(string endpoint,out string ip) {
        ip=null;
        if(string.IsNullOrEmpty(endpoint)||endpoint.Length>21)return false;
        int colon=endpoint.LastIndexOf(':');int port;
        if(colon<=0||!int.TryParse(endpoint.Substring(colon+1),NumberStyles.None,CultureInfo.InvariantCulture,out port)||
            port<1024||port>65535||port==5037||endpoint.Substring(colon+1)!=port.ToString(CultureInfo.InvariantCulture))return false;
        ip=endpoint.Substring(0,colon);
        return PrivateIpv4(ip)!=null;
    }

    // Use only a known service instance with a same-network IPv4 record.
    // A duplicate name with different endpoints is not a safe automatic target.
    string DiscoverEndpoint(string instance,string service,CancellationToken token,int timeout) {
        bool ambiguous;
        return DiscoverEndpoint(instance,service,token,timeout,out ambiguous);
    }
    string DiscoverEndpoint(string instance,string service,CancellationToken token,int timeout,out bool ambiguous) {
        ambiguous=false;
        var result=Request("mdns_discover","mdns services",timeout,token,false);
        if(!result.Success||result.Output.Length>DiscoveryLimit)return null;
        string endpoint=null;
        foreach(string row in result.Output.Split('\n')) {
            string[] fields=row.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            string ip;
            if(fields.Length!=3||(instance!=null&&!string.Equals(fields[0],instance,StringComparison.OrdinalIgnoreCase))||
                fields[1].TrimEnd('.')!=service||!TryEndpoint(fields[2],out ip)||!localNetwork(ip))continue;
            if(service==LegacyService&&!ValidAddress(fields[2]))continue;
            if(endpoint!=null&&endpoint!=fields[2]) {
                ambiguous=true;
                Record("step=mdns_match result=ambiguous");
                return null;
            }
            endpoint=fields[2];
        }
        Record("step=mdns_match result="+(endpoint==null?"absent":"found"));
        return endpoint;
    }

    WirelessResult RecoverLegacy(string oldAddress,string identity,WirelessResult original,CancellationToken token) {
        if(!Regex.IsMatch(identity,@"\A[A-Za-z0-9_-]{1,59}\z",RegexOptions.CultureInvariant))return original;
        var address=DiscoverEndpoint("adb-"+identity,LegacyService,token,1200);
        if(address==null||address==oldAddress)return original;
        return ConnectSavedCore(address,identity,token,1800,1000,3500);
    }

    public WirelessResult PairAndConnect(string address,string code,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(!ValidPairingCode(code))return WirelessResult.Failed("请输入六位配对码。",false,"pair_input_invalid");
        if(pair==null)return WirelessResult.Failed("无线配对组件不可用。",false,"pair_unavailable");
        if(string.IsNullOrEmpty(address)) {
            // A new adb server may need a short moment to populate its discovery cache.
            for(int attempt=0;attempt<4;attempt++) {
                bool ambiguous;
                address=DiscoverEndpoint(null,PairingCodeService,token,900,out ambiguous);
                if(ambiguous)return WirelessResult.Failed("发现多台手机，请填写要连接的地址。",false,"pair_address_required");
                if(address!=null)break;
                if(attempt<3)wait(350,token);
            }
            if(address==null)return WirelessResult.Failed("未找到配对设备，请填写手机显示的地址。",false,"pair_address_required");
        }
        string ip;
        if(!TryEndpoint(address,out ip))return WirelessResult.Failed("请核对配对地址和端口。",false,"pair_input_invalid");
        if(!localNetwork(ip))return WirelessResult.Failed("请将手机和电脑连到同一 Wi-Fi。",false,"different_subnet");

        // Do not put the one-time code in process arguments, settings, or diagnostics.
        var reply=pair(address,code,7000,token)??AdbCommandResult.Legacy(null);
        token.ThrowIfCancellationRequested();
        var matched=reply.Success&&reply.Output.Length<=DiscoveryLimit?PairReply.Match(reply.Output):Match.Empty;
        string guid=matched.Success?matched.Groups[2].Value:null;
        if(!matched.Success||matched.Groups[1].Value!=address||!ValidPairingGuid(guid)) {
            Record("step=android_pair result="+(reply.TimedOut?"timeout":"not_confirmed"));
            return WirelessResult.Failed("配对失败，请在手机上获取新配对码。",false,"pair_failed");
        }
        Record("step=android_pair result=confirmed");
        // AOSP's GUID ends in six random characters, with the phone serial before them.
        // Keep a target identity even if the connection service is slow to appear.
        var identity=Regex.Match(guid,@"\Aadb-(.+)-[A-Za-z0-9]{6}\z",RegexOptions.CultureInvariant);
        string expected=identity.Success&&ValidIdentity(identity.Groups[1].Value)?identity.Groups[1].Value:null;
        var result=ConnectPaired(guid,expected,token,true);
        if(result.Code=="paired_not_discovered"&&expected!=null) {
            result.PairingGuid=guid;
            result.Identity=expected;
        }
        return result;
    }

    WirelessResult ConnectPaired(string guid,string identity,CancellationToken token,bool justPaired) {
        string registered=guid+"."+PairingService;
        var watch=Stopwatch.StartNew();
        int attempts=justPaired?5:3;
        for(int index=0;index<attempts&&watch.ElapsedMilliseconds<7000;index++) {
            token.ThrowIfCancellationRequested();
            var endpoint=DiscoverEndpoint(guid,PairingService,token,TimeLeft(watch,1200));
            // ADB may already have the named TLS transport while its discovery cache is refreshing.
            string serial=FindConnectedService(registered,endpoint,token,TimeLeft(watch,1100));
            if(serial==null&&endpoint!=null&&watch.ElapsedMilliseconds<7000) {
                // Dial the validated LAN address, not a hostname that could fall back to DNS.
                var connected=Request("connect_paired","connect "+endpoint,TimeLeft(watch,1800),token,false);
                if(connected.Reason=="unauthorized")return PairedAuthorizationFailed();
                if(connected.Success&&ConnectedResponse(connected.Output)&&watch.ElapsedMilliseconds<7000)
                    serial=FindConnectedService(registered,endpoint,token,TimeLeft(watch,1100));
            }
            if(serial!=null&&watch.ElapsedMilliseconds<7000) {
                var target=DeviceTarget.Serial(serial,true);
                var proof=Request("paired_identity","-s "+serial+" shell getprop persist.adb.wifi.guid",TimeLeft(watch,900),token,false);
                string visibleGuid=proof.Success?proof.Output.Trim():"";
                if(visibleGuid.Length>0&&!string.Equals(visibleGuid,guid,StringComparison.OrdinalIgnoreCase)) {
                    Record("step=verify_paired_guid result=mismatch");
                    return WirelessResult.Failed("发现的设备与配对记录不一致。\n请在手机上重新配对。",false,"identity_mismatch");
                }
                if(proof.Reason=="unauthorized")return PairedAuthorizationFailed();
                // Some Android builds do not expose this property to shell; the hardware
                // serial still has to match the identity from pairing or a previous success.
                string actual=proof.Success&&(visibleGuid.Length>0||identity!=null)&&watch.ElapsedMilliseconds<7000?
                    ReadId(target,identity,token,TimeLeft(watch,2000)/2+1):null;
                if(actual!=null) {
                    if(identity!=null&&actual!=identity) {
                        Record("step=verify_paired_identity result=mismatch");
                        return WirelessResult.Failed("发现的设备与原手机不一致。\n请对当前手机重新配对。",false,"identity_mismatch");
                    }
                    Record("step=verify_paired_identity result=ok");
                    return new WirelessResult {Target=target,Address="",Identity=actual,PairingGuid=guid};
                }
            }
            if(index+1<attempts&&watch.ElapsedMilliseconds<7000)wait(TimeLeft(watch,350),token);
        }
        string message=justPaired&&identity!=null?"配对成功，尚未发现手机的连接服务。\n保持无线调试开启，再试无线连接。":
            justPaired?"暂时无法确认手机身份。\n请保持无线调试开启，重新配对。":"找不到已配对的手机。\n请打开手机的无线调试并确认同一 Wi-Fi。";
        return WirelessResult.Failed(message,true,"paired_not_discovered");
    }

    static int TimeLeft(Stopwatch watch,int cap){return (int)Math.Max(1,Math.Min(cap,7000-watch.ElapsedMilliseconds));}

    string FindConnectedService(string registered,string endpoint,CancellationToken token,int timeout) {
        var list=Request("paired_transport","devices -l",timeout,token,false);
        if(!list.Success||list.Output.Length>DiscoveryLimit)return null;
        string serial=null;
        foreach(var line in list.Output.Split('\n')) {
            var fields=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            if(fields.Length<2||fields[1]!="device"||!DeviceTarget.ValidId(fields[0])||
                (!fields[0].TrimEnd('.').Equals(registered,StringComparison.OrdinalIgnoreCase)&&fields[0]!=endpoint))continue;
            if(fields[0].TrimEnd('.').Equals(registered,StringComparison.OrdinalIgnoreCase))return fields[0];
            serial=fields[0];
        }
        return serial;
    }
    static WirelessResult PairedAuthorizationFailed() {
        return WirelessResult.Failed("手机已拒绝此次调试连接。\n请打开无线调试并重新配对。",false,"unauthorized");
    }
}
