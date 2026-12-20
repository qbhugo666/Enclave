using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

// A single coalescing writer: slow redaction/disk work never runs in the UI tick.
sealed class SessionLogStore {
    readonly string path;
    readonly Func<string,string> redact;
    readonly object gate=new object();
    Task worker;
    string pending;
    bool running,failed;
    public bool Failed {get{lock(gate)return failed;}}
    public SessionLogStore(string path):this(path,DiagnosticReport.Redact){}
    internal SessionLogStore(string path,Func<string,string> redact){this.path=path;this.redact=redact;}
    public void Save(string text) {
        lock(gate) {
            pending=text;
            if(running)return;
            running=true;worker=Task.Run(new Action(Persist));
        }
    }
    void Persist() {
        for(;;) {
            string text;
            lock(gate){text=pending;pending=null;if(text==null){running=false;return;}}
            try{File.WriteAllText(path,redact(text),new UTF8Encoding(true));lock(gate)failed=false;}
            catch{lock(gate)failed=true;}
        }
    }
    public bool Drain(int timeout) {
        Task current;lock(gate)current=worker;
        return current==null||current.Wait(timeout);
    }
}
