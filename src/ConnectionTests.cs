using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

static class ConnectionTests {
    const string Address="192.168.50.20:5555",Identity="TEST_PHONE";
    public static void Run() {
        Assert(WirelessConnection.ValidAddress(Address),"Local address rejected");
        foreach(string invalid in new[]{null,"", "8.8.8.8:5555","127.0.0.1:5555","192.168.50.20:5037","192.168.50.20:5555 --evil","192.168.050.20:5555","10.0.0.999:5555","[::1]:5555"})
            Assert(!WirelessConnection.ValidAddress(invalid),"Unsafe or unsupported endpoint accepted");
        Assert(!DeviceTarget.ValidId("device\" -d") && !DeviceTarget.ValidId("device\nother"),"Unsafe selector accepted");
        Assert(WirelessConnection.WifiAddress("3: rmnet0 inet 10.1.1.2/24\n37: wlan0    inet 192.168.50.20/24 brd 192.168.50.255 scope global wlan0\n")=="192.168.50.20","Wrong Wi-Fi interface");
        Assert(WirelessConnection.WifiAddress("37: wlan0 inet6 fd00::1/64")==null,"IPv6 misread as IPv4");
        var calls=new List<string>();
        Func<string,int,CancellationToken,string> fake=(args,timeout,token)=>{
            calls.Add(args);token.ThrowIfCancellationRequested();
            if(args=="-d get-serialno")return Identity+"\n";
            if(args=="-s "+Identity+" shell ip -o -4 addr show")return "37: wlan0 inet 192.168.50.20/24\n";
            if(args.EndsWith(" shell getprop ro.serialno"))return Identity+"\n";
            if(args.EndsWith(" shell getprop service.adb.tcp.port"))return "\n";
            if(args.EndsWith(" tcpip 5555"))return "restarting in TCP mode port: 5555\n";
            if(args=="connect "+Address)return "connected to "+Address;
            if(args=="mdns services")return "List of discovered mdns services\n";
            throw new Exception("Unexpected connection command: "+args);
        };
        var result=new WirelessConnection(fake,ip=>true).SetupOrConnect("","",CancellationToken.None);
        Assert(result.Success && result.Target.IsWireless && result.Target.Selector=="-s "+Address,"Setup did not select wireless");
        Assert(result.Identity==Identity && calls.Contains("-s "+Identity+" tcpip 5555"),"USB identity/setup missing");
        calls.Clear();
        result=new WirelessConnection(fake,ip=>true).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(result.Success && calls.Count==2 && calls[0]=="connect "+Address && calls[1]=="-s "+Address+" shell getprop ro.serialno","Reconnect touched USB or skipped identity check");
        calls.Clear();
        result=new WirelessConnection(fake,ip=>false).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(!result.Success && !calls.Exists(a=>a.StartsWith("connect ")),"Connected outside the local network");
        result=new WirelessConnection((a,t,c)=>a.StartsWith("connect ")?"already connected to "+Address:"OTHER_PHONE",ip=>true).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(!result.Success && !result.Retry,"Wrong device at an old address was accepted");
        result=new WirelessConnection((a,t,c)=>a.StartsWith("connect ")?"failed to connect":null,ip=>true).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(!result.Success && result.Retry,"ADB exit-success connection failure was accepted");
        result=new WirelessConnection((a,t,c)=>null,ip=>true).SetupOrConnect("","",CancellationToken.None);
        Assert(!result.Success && !result.Retry,"Missing USB setup should request a cable");
        calls.Clear();
        result=new WirelessConnection((a,t,c)=>a=="-d get-serialno"?null:fake(a,t,c),ip=>true).SetupOrConnect(Address,Identity,CancellationToken.None);
        Assert(result.Success && !calls.Exists(a=>a.Contains("tcpip")),"Saved wireless connection requires USB");
        int attempts=0;
        result=new WirelessConnection((a,t,c)=>a.StartsWith("connect ") && ++attempts==1?null:fake(a,t,c),ip=>true).SetupOrConnect("","",CancellationToken.None);
        Assert(result.Success && attempts==2,"Transient adbd restart did not recover");
        DetailedAdbFailures();
        WirelessFailureDetails(fake);
        using(var cancellation=new CancellationTokenSource()) {
            cancellation.Cancel();bool cancelled=false;
            try{new WirelessConnection(fake,ip=>true).ConnectSaved(Address,Identity,cancellation.Token);}catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled,"Cancelled setup continued");
        }
        using(var xml=new StringReader("<Preferences><Quality>2</Quality></Preferences>")) {
            var preferences=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(xml);
            Assert(preferences.Connection==1 && preferences.WirelessAddress=="" && preferences.WirelessIdentity=="","Legacy configuration migration failed");
        }
        // Every screen-state session retains the selected transport rather than falling back to -d.
        using(var session=new DeviceStateSession("unused",DeviceTarget.Serial(Address,true))) {
            var target=(DeviceTarget)typeof(DeviceStateSession).GetField("target",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(session);
            Assert(target.Selector=="-s "+Address,"Screen-state session lost its wireless target");
        }
        Console.WriteLine("PASS: wireless setup/reconnect, interface/address validation, identity mismatch, failed ADB connect, transient restart, cancellation and settings migration.");
    }
    static void DetailedAdbFailures() {
        string command=Path.Combine(Environment.SystemDirectory,"cmd.exe");
        var result=AdbCommand.RunDetailed(command,"/d /c \"echo TEST_OUT & echo TEST_ERR 1>&2 & exit /b 17\"",3000,CancellationToken.None);
        Assert(!result.Success && result.ExitCode==17 && result.Output.Contains("TEST_OUT") && result.Error.Contains("TEST_ERR"),"ADB details lost stdout, stderr or exit code");
        Assert(AdbCommand.Run(command,"/d /c exit /b 17",3000,CancellationToken.None)==null,"Legacy ADB wrapper accepted a nonzero exit");
        result=AdbCommand.RunDetailed("Enclave-Test-Missing-Adb.exe","",100,CancellationToken.None);
        Assert(!result.Success && result.StartFailed && result.Reason=="start_failed","ADB start failure not classified");
        string powershell=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell\\v1.0\\powershell.exe");
        var watch=System.Diagnostics.Stopwatch.StartNew();
        result=AdbCommand.RunDetailed(powershell,"-NoProfile -NonInteractive -Command Start-Sleep -Seconds 5",120,CancellationToken.None);
        Assert(result.TimedOut && !result.Success && result.Reason=="timeout" && watch.ElapsedMilliseconds<2000,"ADB timeout was not bounded/classified");
        using(var cancellation=new CancellationTokenSource(120)) {
            bool cancelled=false;watch.Restart();
            try {AdbCommand.RunDetailed(powershell,"-NoProfile -NonInteractive -Command Start-Sleep -Seconds 5",3000,cancellation.Token);}catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled && watch.ElapsedMilliseconds<2000,"In-flight ADB request ignored cancellation");
        }
        using(var cancellation=new CancellationTokenSource()) {
            cancellation.Cancel();bool cancelled=false;
            try {AdbCommand.RunDetailed(command,"/d /c exit /b 0",3000,cancellation.Token);}catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled,"Detailed ADB cancelled request executed");
        }
    }
    static void WirelessFailureDetails(Func<string,int,CancellationToken,string> fake) {
        var calls=new List<string>();
        var result=new WirelessConnection((a,t,c)=>{calls.Add(a);return a.EndsWith("getprop ro.serialno")?"\n":a.EndsWith("getprop ro.boot.serialno")?Identity:fake(a,t,c);},ip=>true).SetupOrConnect("","",CancellationToken.None);
        Assert(result.Success && calls.Contains("-s "+Identity+" shell getprop ro.boot.serialno") && calls.Contains("-s "+Address+" shell getprop ro.boot.serialno"),"Boot serial fallback did not verify both transports");
        result=new WirelessConnection((a,t,c)=>a.EndsWith("getprop ro.serialno")?(a.StartsWith("-s "+Address)?"OTHER_PROPERTY":"\n"):a.EndsWith("getprop ro.boot.serialno")?Identity:fake(a,t,c),ip=>true).SetupOrConnect("","",CancellationToken.None);
        Assert(result.Success,"Identity fallback differs between USB and TCP transport");
        result=new WirelessConnection((a,t,c)=>a.EndsWith("getprop ro.serialno") || a.EndsWith("getprop ro.boot.serialno")?"\n":fake(a,t,c),ip=>true).SetupOrConnect("","",CancellationToken.None);
        Assert(!result.Success && result.Code=="identity_unavailable","Unavailable unique identity was accepted");
        foreach(string invalid in new[]{"unknown","null","undefined","00000000"})Assert(!WirelessConnection.HasSaved(Address,invalid),"Placeholder identity accepted");

        var log=new List<string>();var waits=new List<int>();int attempts=0;
        Func<string,int,CancellationToken,AdbCommandResult> late=(a,t,c)=>{
            c.ThrowIfCancellationRequested();
            if(a.StartsWith("connect ") && ++attempts<5)return new AdbCommandResult {ExitCode=1,Error="cannot connect to "+Address+": connection refused"};
            return AdbCommandResult.Legacy(fake(a,t,c));
        };
        result=new WirelessConnection(late,ip=>true,log.Add,(delay,token)=>{token.ThrowIfCancellationRequested();waits.Add(delay);}).SetupOrConnect("","",CancellationToken.None);
        Assert(result.Success && attempts==5 && waits.Count==4 && waits[3]>waits[0],"adbd readiness retry is still too short");
        string events=string.Join("\n",log.ToArray());
        Assert(events.Contains("result=connection_refused") && events.Contains("step=verify_identity result=ok") && !events.Contains(Address) && !events.Contains(Identity),"Wireless diagnostic stages are missing or contain a device identifier");
        WirelessDetailRedaction(fake);

        int identityRequests=0;
        result=new WirelessConnection((a,t,c)=>{if(a.Contains("getprop"))identityRequests++;return new AdbCommandResult {ExitCode=0,Output="failed to connect to "+Address};},ip=>true,null,(delay,token)=>{}).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(!result.Success && result.Code=="connect_failed" && identityRequests==0,"ADB exit-zero textual failure attempted identity verification");
        result=new WirelessConnection((a,t,c)=>new AdbCommandResult {TimedOut=true},ip=>true,null,(delay,token)=>{}).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(!result.Success && result.Retry && result.Code=="timeout","Wireless timeout details lost");
        result=new WirelessConnection((a,t,c)=>new AdbCommandResult {ExitCode=1,Error="device unauthorized"},ip=>true,null,(delay,token)=>{}).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(!result.Success && !result.Retry && result.Code=="unauthorized","Authorization failure not distinguished");
        result=new WirelessConnection((a,t,c)=>new AdbCommandResult {ExitCode=1,Error="more than one device/emulator"},ip=>true,null,(delay,token)=>{}).SetupOrConnect("","",CancellationToken.None);
        Assert(!result.Success && result.Code=="multiple_devices","Multiple USB devices hidden by initial-setup prompt");
        Assert(new AdbCommandResult {ExitCode=1,Error="error: device 'TEST_ONLY' not found"}.Reason=="device_not_found" && new AdbCommandResult {ExitCode=1,Error="Permission denied"}.Reason=="permission_denied","ADB absence or permission details not classified");
        Assert(WirelessConnection.WifiAddress("37: wlan0@if52 inet 192.168.50.20/24\n")=="192.168.50.20","Named Wi-Fi link suffix not parsed");
        using(var cancellation=new CancellationTokenSource()) {
            bool cancelled=false;
            try {new WirelessConnection((a,t,c)=>a.StartsWith("connect ")?new AdbCommandResult {ExitCode=1,Error="connection refused"}:AdbCommandResult.Legacy(fake(a,t,c)),ip=>true,null,(delay,token)=>{cancellation.Cancel();token.ThrowIfCancellationRequested();}).SetupOrConnect("","",cancellation.Token);}catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled,"adbd settle retry ignored cancellation");
        }
        Console.WriteLine("PASS: detailed ADB stderr/exit/timeout/start failure, unique identity fallback, delayed adbd readiness, privacy-safe stages and explicit wireless failure codes.");
    }
    static void WirelessDetailRedaction(Func<string,int,CancellationToken,string> fake) {
        var log=new List<string>();
        var result=new WirelessConnection((a,t,c)=>new AdbCommandResult {ExitCode=1,Error="Vendor transport mode is unsupported for device 'TEST_DETAIL_PHONE' at "+Address+"\r\nextra reason"},ip=>true,log.Add,(delay,token)=>{}).ConnectSaved(Address,Identity,CancellationToken.None);
        string events=string.Join("\n",log.ToArray());
        Assert(!result.Success && events.Contains("Vendor transport mode is unsupported") && events.Contains("extra reason") && !events.Contains("TEST_DETAIL_PHONE") && !events.Contains(Address),"Unknown ADB error was lost or its identifier leaked");
        string detail=log.Find(value=>value.Contains(" detail="));
        Assert(detail!=null && !detail.Contains("\r") && !detail.Contains("\n"),"ADB error detail is not one line");
        log.Clear();
        result=new WirelessConnection((a,t,c)=>a.EndsWith("shell ip -o -4 addr show")?new AdbCommandResult {ExitCode=1,Error="Vendor Wi-Fi mode unsupported for "+Identity+"; attempted adb "+a}:AdbCommandResult.Legacy(fake(a,t,c)),ip=>true,log.Add,(delay,token)=>{}).SetupOrConnect("","",CancellationToken.None);
        events=string.Join("\n",log.ToArray());
        Assert(!result.Success && events.Contains("Vendor Wi-Fi mode unsupported") && !events.Contains(Identity) && !events.Contains("shell ip -o -4 addr show"),"ADB error leaked a selector or full command");
        log.Clear();
        new WirelessConnection((a,t,c)=>new AdbCommandResult {ExitCode=0,Output="Unknown transport response "+Address,Error="* daemon not running; starting now at tcp:5037\r\n* daemon started successfully\r\n"},ip=>true,log.Add,(delay,token)=>{}).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(string.Join("\n",log.ToArray()).Contains("Unknown transport response"),"Daemon startup noise hid the actual connection response");
        log.Clear();
        new WirelessConnection((a,t,c)=>new AdbCommandResult {ExitCode=1,Error="Useful failure: "+new string('x',1200)},ip=>true,log.Add,(delay,token)=>{}).ConnectSaved(Address,Identity,CancellationToken.None);
        detail=log.Find(value=>value.Contains(" detail="));
        Assert(detail!=null && detail.Substring(detail.IndexOf(" detail=")+8).Length<=512 && detail.Contains("Useful failure"),"ADB error detail is not bounded");
        log.Clear();
        new WirelessConnection((a,t,c)=>AdbCommandResult.Legacy(fake(a,t,c)),ip=>true,log.Add,(delay,token)=>{}).ConnectSaved(Address,Identity,CancellationToken.None);
        Assert(!log.Exists(value=>value.Contains(" detail=")),"Successful ADB request logged raw output");
        Console.WriteLine("PASS: bounded one-line ADB failure detail retains unknown reasons and hides identifiers/commands; successful output is omitted.");
    }
    public static void CheckMenu(MainWindow window) {
        typeof(MainWindow).GetMethod("BuildMenu",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(window,null);
        var menu=(ContextMenuStrip)typeof(MainWindow).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window);
        var connection=menu.Items[0] as ToolStripMenuItem;
        Assert(connection!=null && connection.DropDownItems.Count==2,"Connection menu missing");
        string[] labels={"有线","无线"};
        for(int i=0;i<2;i++)Assert(connection.DropDownItems[i].Text==labels[i],"Connection menu is not concise");
        WifiIconTests.Run(connection);
    }
    static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
}
