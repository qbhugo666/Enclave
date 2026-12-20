using System;
using System.IO;
using System.Reflection;
using System.Text;

static class DiagnosticIntegrationTests {
    public static void Run() {
        string directory=Path.Combine(Path.GetTempPath(),"Enclave-diagnostic-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        string session=Path.Combine(directory,"last-session.log");
        try {
            File.WriteAllText(session,"Device serial: FAKE_PREVIOUS_ID\nSTEP=connect RESULT=timeout\n",Encoding.UTF8);
            using(var host=new MainWindow(directory)) {
                var append=typeof(MainWindow).GetMethod("Append",BindingFlags.Instance|BindingFlags.NonPublic);
                var flush=typeof(MainWindow).GetMethod("FlushLog",BindingFlags.Instance|BindingFlags.NonPublic);
                append.Invoke(host,new object[]{"Device serial: FAKE_CURRENT_ID"});
                append.Invoke(host,new object[]{"ERROR: device 'FAKE_CURRENT_ID' not found; endpoint=192.168.20.30:5555"});
                string report=host.DiagnosticSnapshot();
                if(!report.Contains(Theme.Version)||!report.Contains("timeout")||!report.Contains("not found")||!report.Contains("投屏区域")||!report.Contains("SESSION_START"))throw new Exception("Runtime report lost previous/current failure or snapshot");
                if(report.Contains("FAKE_CURRENT_ID")||report.Contains("FAKE_PREVIOUS_ID")||report.Contains("192.168.20.30"))throw new Exception("Runtime report leaked synthetic private identifiers");
                if(!report.Contains("投屏引擎：未运行")||report.Contains("电脑输入法：启用"))throw new Exception("Home diagnostics claimed an active runtime");
                var page=(ConnectionHome)typeof(MainWindow).GetField("connectionHome",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(host);
                page.ShowTransports(PhonePlatform.Ios);
                page.BeginConnecting(ConnectionMode.Wireless);
                string ios=host.DiagnosticSnapshot();
                if(!ios.Contains("iOS 无线")||ios.Contains("画质：")||ios.Contains("电脑输入法：启用"))throw new Exception("iPhone diagnostics used an Android transport or control path");
                flush.Invoke(host,null);host.DrainLog();string persisted=File.ReadAllText(session,Encoding.UTF8);
                if(persisted.Contains("FAKE_CURRENT_ID")||persisted.Contains("192.168.20.30")||!persisted.Contains("not found"))throw new Exception("Session checkpoint lost its error or was not redacted");
                if(!System.Text.RegularExpressions.Regex.IsMatch(persisted,@"\d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2} SESSION_START"))throw new Exception("Session events lack local timestamps");
                // A live diagnostic view takes a fresh snapshot, rather than a startup-only copy.
                append.Invoke(host,new object[]{"STEP=late_failure RESULT=connection_refused"});
                if(!host.DiagnosticSnapshot().Contains("late_failure"))throw new Exception("Live diagnostic snapshot is stale");
            }
        } finally {if(File.Exists(session))File.Delete(session);if(Directory.Exists(directory))Directory.Delete(directory);}
        Console.WriteLine("PASS: live runtime diagnostics, current/previous sessions, timestamps and redacted local checkpoints.");
    }
}
