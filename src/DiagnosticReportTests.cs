using System;
using System.Text;

static class DiagnosticReportTests {
    public static void Run() {
        string current="2026-11-05 15:32:10 STEP=wireless.connect RESULT=failed\n"+
            "INFO:     -->   (usb)  FAKE_PHONE_12345 device Redmi_Turbo_4\n"+
            "DEBUG: Device serial: FAKE_PHONE_12345\n"+
            "Identity=FAKE_IDENTITY\n"+
            "ERROR: device 'FAKE_PHONE_12345' not found\n"+
            "command=-s FAKE_PHONE_12345 shell getprop ro.product.model\n"+
            "adb -s 192.168.50.20:5555 shell\n"+
            "unable to connect to 192.168.50.20:5555: connection refused\n"+
            "IPv6=[2001:db8::1234]:5555 MAC=aa:bb:cc:dd:ee:ff\n"+
            "SSID=My Private Home WiFi\n"+
            "Authorization=Bearer BearerToken_FAKE\n"+
            "{\"api_key\":\"FAKE_KEY_12345\"}\n"+
            "password='FAKE_PASSWORD'\n"+
            "ERROR: Access to the path 'C:\\Users\\FakeOwner\\Desktop\\sample app.exe' is denied.\n"+
            "E:/PrivateInstall/sample.exe: Access is denied\n"+
            "Username=FakeOwnerOnly\n"+
            "ADB host=adb-FAKEID-random._adb-tls-connect._tcp\n"+
            "无线设置未完成，请保持数据线连接后重试。\n"+
            "Texture: 1220x2712 FPS=120 QUERY_MS=16\n";
        string report=DiagnosticReport.Build("版本=0.7.7.0\nAndroid=17\n连接方式=无线",current,"previous diagnostic mentions FAKE_PHONE_12345");
        foreach(string secret in new[]{"FAKE_PHONE_12345","FAKE_IDENTITY","192.168.50.20","2001:db8::1234","aa:bb:cc:dd:ee:ff","My Private Home WiFi","BearerToken_FAKE","FAKE_KEY_12345","FAKE_PASSWORD","FakeOwner","FakeOwnerOnly","PrivateInstall","FAKEID-random"})
            Assert(!report.Contains(secret),"Export leaked a synthetic private value: "+secret);
        foreach(string useful in new[]{"当前快照","本次连接过程","上次连接记录","0.7.7.0","Android=17","2026-11-05 15:32:10","STEP=wireless.connect","connection refused","not found","is denied","Redmi_Turbo_4","无线设置未完成","1220x2712","FPS=120","QUERY_MS=16"})
            Assert(report.Contains(useful),"Export lost useful context: "+useful);
        string empty=DiagnosticReport.Build(null,null,null);
        Assert(empty.Contains("暂无记录"),"Empty report is not usable");
        string huge=new string('x',200000);
        report=DiagnosticReport.Build(huge,huge,huge);
        Assert(report.Length<84*1024 && report.Contains("省略"),"Single-line input is not bounded");
        var repeated=new StringBuilder();for(int i=0;i<10000;i++)repeated.AppendLine("2026-11-05 STEP=connect RESULT=failed timeout");huge=repeated.ToString();
        report=DiagnosticReport.Build(huge,huge,huge);
        Assert(report.Length<84*1024 && report.Contains("STEP=connect"),"Long reports are not bounded or lost recent events");
        Assert(DiagnosticReport.Redact("TIME=14:28:05 VERSION=0.7.7.0 WINDOWS=10.0.22631.0").Contains("TIME=14:28:05 VERSION=0.7.7.0"),"Time/version was treated as an address");
        string sdkLog="14:28:05.123 +08:00 SESSION_START VERSION=0.7.7 CORE=5.0.1\nINFO: scrcpy 5.0.1\nINFO: SDL 3.4.18 / ADB 1.0.41\nMODEL=Redmi Turbo 4 ANDROID=17\nSTEP=wireless.connect RESULT=failed REASON=timeout ELAPSED_MS=3000\nINFO: Texture: 1220x2712; 120 fps\n";
        Assert(DiagnosticReport.Redact(sdkLog)==sdkLog,"Standard timestamps, SDK versions or failure metrics were filtered");
        string scrubbed=DiagnosticReport.Redact(current);
        Assert(DiagnosticReport.Redact(scrubbed)==scrubbed,"Reading an already-redacted previous session changed its diagnostic content");
        string sequence=DiagnosticReport.Redact("14:28:05.123 Device serial: WHOLE_LOG_FAKE\n14:28:05.130 failure for WHOLE_LOG_FAKE timeout\n");
        Assert(!sequence.Contains("WHOLE_LOG_FAKE") && sequence.Contains("timeout"),"Whole-log redaction lost identifier context or error reason");
        Console.WriteLine("PASS: diagnostic report privacy, retained reasons, cross-section identifiers, Chinese sections and bounded output.");
    }
    static void Assert(bool value,string message){if(!value)throw new Exception(message);}
}
