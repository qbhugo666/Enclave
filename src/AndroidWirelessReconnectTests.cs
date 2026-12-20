using System;
using System.Collections.Generic;
using System.Threading;

static class AndroidWirelessReconnectTests {
    const string OldAddress="192.168.50.20:5555",NewAddress="192.168.50.73:5555",Identity="TEST_PHONE";
    const string Guid="adb-TEST_PHONE-A1b2C3",Tls=Guid+"._adb-tls-connect._tcp";
    const string Remote="192.168.50.73:41789";

    public static void LegacyAddressChange() {
        var calls=new List<string>();
        var service=new WirelessConnection((args,timeout,token)=>{
            calls.Add(args);
            if(args=="connect "+OldAddress)return "cannot connect: connection refused";
            if(args=="mdns services")return "List of discovered mdns services\n"+
                "adb-TEST_PHONE_OTHER\t_adb._tcp.\t192.168.50.24:5555\n"+
                "adb-TEST_PHONE\t_adb._tcp.\t"+NewAddress+"\n";
            if(args=="connect "+NewAddress)return "connected to "+NewAddress;
            if(args=="-s "+NewAddress+" shell getprop ro.serialno")return Identity;
            return null;
        },ip=>ip.StartsWith("192.168.50.",StringComparison.Ordinal));
        var result=service.ConnectSaved(OldAddress,Identity,CancellationToken.None);
        Check(result.Success&&result.Address==NewAddress&&result.Target.Selector=="-s "+NewAddress,
            "A verified phone at its new address could not reconnect without USB");
        Check(!calls.Exists(c=>c.Contains("192.168.50.24")||c.Contains("tcpip")||c.StartsWith("disconnect")),"Discovery touched a different or unrequested device");
    }

    public static void Run() {
        LegacyAddressChange();
        StartupRecovery();
        PairAndResume();
        PairingDiscoveryGuards();
        GuardWrongDevice();
        Console.WriteLine("PASS: Android saved address change, bounded paired-service recovery, one-time code handling, and exact reconnect identity.");
    }

    static void StartupRecovery() {
        foreach(var outcome in new[]{"retry","usb","wrong","cancel"}) {
            int dials=0,usbProbes=0;
            using(var cancellation=new CancellationTokenSource()) {
                var service=new WirelessConnection((args,timeout,token)=>{
                    if(args=="connect "+OldAddress) {
                        dials++;
                        return AdbCommandResult.Legacy(dials==(outcome=="retry"?2:3)?"connected to "+OldAddress:"cannot connect: timed out");
                    }
                    if(args=="-d get-serialno"){usbProbes++;return AdbCommandResult.Legacy("USB_PHONE");}
                    if(args.EndsWith("shell ip -o -4 addr show"))return AdbCommandResult.Legacy("3: wlan0 inet 192.168.50.20/24");
                    if(args.EndsWith("getprop service.adb.tcp.port"))return AdbCommandResult.Legacy("5555");
                    if(args.EndsWith("getprop ro.serialno"))
                        return AdbCommandResult.Legacy(outcome=="wrong"?"OTHER_PHONE":Identity);
                    return AdbCommandResult.Legacy("");
                },ip=>true,null,(delay,token)=>{
                    if(outcome=="cancel")cancellation.Cancel();
                    token.ThrowIfCancellationRequested();
                });
                Check(!service.ConnectSaved(OldAddress,Identity,cancellation.Token).Success,
                    "The old single-attempt startup unexpectedly recovered");
                dials=0;
                try {
                    var result=service.ConnectAtStartup(OldAddress,Identity,cancellation.Token,null);
                    Check(outcome!="cancel","Startup ignored cancellation");
                    if(outcome=="wrong")Check(!result.Success&&result.Code=="identity_mismatch"&&dials==2,"Wrong USB phone was used");
                    else Check(result.Success&&dials==(outcome=="retry"?2:3),"Startup failed to recover the same wireless phone");
                    Check(usbProbes==(outcome=="retry"?0:1),"Startup used the wrong recovery path");
                } catch(OperationCanceledException) {
                    Check(outcome=="cancel"&&dials==1&&usbProbes==0,"Cancelled startup triggered more commands");
                }
            }
        }
        Console.WriteLine("PASS: startup retries transient failure, recovers through verified USB, and stops on wrong identity or cancellation.");
    }

    static void PairAndResume() {
        const string endpoint="192.168.50.73:39300",oneTimeCode="031107";
        var calls=new List<string>();var log=new List<string>();
        int pairs=0;bool available=true,connected=false,seenWrong=false;
        string current=Remote,actual=Identity,deviceGuid=Guid;
        var service=new WirelessConnection((args,timeout,token)=>{
            calls.Add(args);token.ThrowIfCancellationRequested();
            if(args=="mdns services")return AdbCommandResult.Legacy(available?
                Guid+"\t_adb-tls-pairing._tcp\t"+endpoint+"\n"+
                Guid+"\t_adb-tls-pairing._tcp.\t"+endpoint+"\n"+
                "outside\t_adb-tls-pairing._tcp\t192.168.60.20:39300\n"+
                Guid+"\t_adb-tls-connect._tcp.\t"+current+"\n"+
                "adb-OTHER-Qq1234\t_adb-tls-connect._tcp\t192.168.50.22:41789\n":"");
            if(args=="devices -l")return AdbCommandResult.Legacy(connected?current+" device transport_id:1\n":Tls+" offline\n");
            if(args=="connect "+current){connected=true;return AdbCommandResult.Legacy("connected to "+current);}
            if(args=="-s "+current+" shell getprop persist.adb.wifi.guid")return AdbCommandResult.Legacy(deviceGuid);
            if(args=="-s "+current+" shell getprop ro.serialno"||args=="-s "+current+" shell getprop ro.boot.serialno")return AdbCommandResult.Legacy(actual);
            seenWrong=true;return AdbCommandResult.Legacy(null);
        },ip=>ip.StartsWith("192.168.50.",StringComparison.Ordinal),log.Add,(delay,token)=>token.ThrowIfCancellationRequested(),
        (address,code,timeout,token)=>{
            pairs++;
            Check(address==endpoint&&code==oneTimeCode,"Pairing endpoint or leading zero in the code was lost");
            return AdbCommandResult.Legacy("Enter pairing code: Successfully paired to "+endpoint+" [guid="+Guid+"]\r\n");
        });
        var result=service.PairAndConnect("",oneTimeCode,CancellationToken.None);
        Check(result.Success&&result.Identity==Identity&&result.PairingGuid==Guid&&result.Target.Selector=="-s "+Remote,
            "Confirmed pairing did not select the verified connection endpoint");
        Check(MirrorArguments.Build(result.Target,1,false).StartsWith("-s "+Remote+" ",StringComparison.Ordinal),"scrcpy lost the verified wireless target");

        calls.Clear();current="192.168.50.99:51440";connected=false;
        result=service.SetupOrConnect("",Identity,CancellationToken.None,Guid);
        Check(result.Success&&result.Target.Selector=="-s "+current&&pairs==1&&!calls.Exists(a=>a.Contains("-d ")||a.Contains("tcpip")||a.Contains(Remote)),
            "Restart at address/port change required another pairing or a cable");

        available=false;calls.Clear();
        result=service.ConnectSaved(OldAddress,Identity,CancellationToken.None,Guid);
        Check(result.Code=="paired_not_discovered"&&calls.FindAll(a=>a=="mdns services").Count==3&&calls.Count==6&&
            !calls.Exists(a=>a.StartsWith("connect ")),"Missing phone downgraded to a stale TCP or unbounded retry");
        result=service.PairAndConnect(endpoint,oneTimeCode,CancellationToken.None);
        Check(!result.Success&&result.PairingGuid==Guid&&result.Identity==Identity,"Successful pairing was thrown away while the connection service was still starting");
        available=true;connected=true;
        deviceGuid="";
        result=service.ConnectSaved("",result.Identity,CancellationToken.None,result.PairingGuid);
        Check(result.Success&&result.Identity==Identity,"Retry after discovery recovered required re-entering the one-time code");

        actual="OTHER_PHONE";
        result=service.ConnectSaved(OldAddress,Identity,CancellationToken.None,Guid);
        Check(result.Code=="identity_mismatch"&&!result.Success,"A mismatching phone was accepted");
        actual=Identity;deviceGuid="adb-MISMATCH-Qq1234";
        result=service.ConnectSaved("",Identity,CancellationToken.None,Guid);
        Check(result.Code=="identity_mismatch"&&!result.Success,"A discovered endpoint impersonating the pairing target was accepted");
        calls.Clear();
        result=service.ConnectSaved("","",CancellationToken.None,Guid);
        Check(result.Code=="setup_required"&&!result.Success&&calls.Count==0,"An incomplete saved pairing requested a device");
        Check(!seenWrong&&!string.Join("\n",log.ToArray()).Contains(oneTimeCode)&&!string.Join("\n",log.ToArray()).Contains(Guid),"Diagnostics exposed pairing data or requested an unrelated target");
        int previousPairs=pairs;
        foreach(var invalid in new[]{"8.8.8.8:41789","127.0.0.1:41789","192.168.50.73:5037","192.168.50.73:41789 --foo"})
            Check(!service.PairAndConnect(invalid,oneTimeCode,CancellationToken.None).Success,"An unsafe pairing address was accepted");
        Check(pairs==previousPairs,"Invalid pair input reached ADB");
        using(var cancelled=new CancellationTokenSource()) {
            var race=new WirelessConnection((a,t,c)=>{cancelled.Cancel();return AdbCommandResult.Legacy("");},ip=>true,null,(delay,token)=>{});
            bool stopped=false;
            try {race.ConnectSaved("",Identity,cancelled.Token,Guid);}catch(OperationCanceledException){stopped=true;}
            Check(stopped,"Cancellation during service discovery leaked a result");
        }
        var retained=new WirelessConnection((args,timeout,token)=>{
            if(args=="mdns services")return "";
            if(args=="devices -l")return Tls+" device transport_id:2\n";
            if(args=="-s "+Tls+" shell getprop persist.adb.wifi.guid")return Guid;
            if(args=="-s "+Tls+" shell getprop ro.serialno")return Identity;
            throw new Exception("Discovery refresh contacted an unrelated target");
        },ip=>true);
        result=retained.ConnectSaved("",Identity,CancellationToken.None,Guid);
        Check(result.Success&&result.Target.Selector=="-s "+Tls,"An existing matching ADB transport was lost while mDNS was briefly absent");
    }

    static void PairingDiscoveryGuards() {
        int lookup=0,pairCount=0;
        string records="adb-test1 _adb-tls-pairing._tcp 192.168.50.31:39300\n"+
            "adb-test2 _adb-tls-pairing._tcp 192.168.50.32:39300\n";
        var service=new WirelessConnection((args,timeout,token)=>{
            Check(args=="mdns services","Code discovery used an unrelated command");
            lookup++;return AdbCommandResult.Legacy(records);
        },ip=>true,null,(ms,token)=>token.ThrowIfCancellationRequested(),(a,c,t,k)=>{
            pairCount++;return AdbCommandResult.Legacy(null);
        });
        var result=service.PairAndConnect("","031107",CancellationToken.None);
        Check(result.Code=="pair_address_required"&&lookup==1&&pairCount==0,"An ambiguous result tried a phone or retried until ambiguity disappeared");
        records="adb-out _adb-tls-pairing._tcp 8.8.8.8:39300\n"+
            "adb-local _adb-tls-pairing._tcp 192.168.50.31:5037\n"+
            "adb-connect _adb-tls-connect._tcp 192.168.50.31:41890\n";
        lookup=0;
        result=service.PairAndConnect(null,"031107",CancellationToken.None);
        Check(result.Code=="pair_address_required"&&lookup==4&&pairCount==0,"Missing pairing service was unbounded or used an invalid endpoint");
    }

    static void GuardWrongDevice() {
        var calls=new List<string>();
        var service=new WirelessConnection((args,timeout,token)=>{
            calls.Add(args);
            if(args=="connect "+OldAddress)return "connection refused";
            if(args=="mdns services")return "adb-TEST_PHONE _adb._tcp "+NewAddress+"\n"+
                "adb-TEST_PHONE _adb._tcp 192.168.50.74:5555\n";
            if(args=="-d get-serialno")return "SECOND_PHONE";
            if(args.Contains("ip -o"))return "37: wlan0 inet 192.168.50.74/24";
            if(args.Contains("getprop"))return "SECOND_PHONE";
            return null;
        },ip=>true);
        var result=service.SetupOrConnect(OldAddress,Identity,CancellationToken.None);
        Check(result.Code=="identity_mismatch"&&!calls.Exists(c=>c.Contains("tcpip")||c=="connect "+NewAddress),
            "An ambiguous discovery or unrelated USB phone was automatically configured");
    }

    static void Check(bool value,string message){if(!value)throw new Exception(message);}
}
