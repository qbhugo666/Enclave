using System;
using System.IO;
using System.Threading;

static class SessionLogStoreTests {
    public static void Run() {
        string file=Path.Combine(Path.GetTempPath(),"Enclave-log-writer-"+Guid.NewGuid().ToString("N")+".txt");
        using(var entered=new ManualResetEvent(false))using(var release=new ManualResetEvent(false)) {
            int writes=0,writerThread=0,caller=Thread.CurrentThread.ManagedThreadId;
            var store=new SessionLogStore(file,text=>{writerThread=Thread.CurrentThread.ManagedThreadId;if(Interlocked.Increment(ref writes)==1){entered.Set();if(!release.WaitOne(3000))throw new Exception("Writer test timed out");}return DiagnosticReport.Redact(text);});
            try {
                store.Save("first");if(!entered.WaitOne(2000))throw new Exception("Writer did not start");
                store.Save("obsolete");store.Save("Device serial: FAKE_WRITER_ID\nSTEP=latest RESULT=timeout");
                if(writerThread==caller)throw new Exception("Log redaction ran on the caller/UI thread");
                release.Set();if(!store.Drain(3000))throw new Exception("Writer did not drain");
                string result=File.ReadAllText(file);
                if(store.Failed||writes!=2||!result.Contains("STEP=latest")||result.Contains("obsolete")||result.Contains("FAKE_WRITER_ID"))throw new Exception("Latest-only redacted checkpoint was not saved");
            } finally {release.Set();store.Drain(3000);if(File.Exists(file))File.Delete(file);}
        }
        Console.WriteLine("PASS: background-only log redaction, serialized latest-only checkpoints and bounded shutdown drain.");
    }
}
