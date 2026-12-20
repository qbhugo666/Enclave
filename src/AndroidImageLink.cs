using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// The desktop chooses the file name. The phone never supplies a path, a shell
// argument, or an extension. Use only the current session's concrete selector.
static class ImageParcel {
    static int Int32BE(BinaryReader reader){
        return reader.ReadByte()<<24|reader.ReadByte()<<16|reader.ReadByte()<<8|reader.ReadByte();
    }
    static string Extension(Stream file){
        byte[] b=new byte[16];
        file.Position=0;
        if(file.Read(b,0,b.Length)!=b.Length)throw new InvalidDataException();
        if(b[0]==137&&b[1]==80&&b[2]==78&&b[3]==71&&b[4]==13&&b[5]==10&&b[6]==26&&b[7]==10)return ".png";
        if(b[0]==255&&b[1]==216&&b[2]==255)return ".jpg";
        string mark=Encoding.ASCII.GetString(b);
        if(Regex.IsMatch(mark,@"\AGIF8[79]a"))return ".gif";
        if(mark.Substring(0,4)=="RIFF"&&mark.Substring(8,4)=="WEBP")return ".webp";
        if(mark.Substring(4,4)=="ftyp"){
            switch(mark.Substring(8,4)){
                case "avif": case "avis":return ".avif";
                case "heic": case "heix": case "hevc": case "hevx":return ".heic";
                case "mif1":case "msf1":return ".heif";
            }
        }
        throw new InvalidDataException();
    }
    internal static void Save(Stream stream,string dir,DateTime timestamp,CancellationToken token,string fixtureHash=null){
        if(!Directory.Exists(dir))throw new DirectoryNotFoundException();
        var reader=new BinaryReader(stream);
        if(Int32BE(reader)!=0x46444931)throw new InvalidDataException();
        var temp=Path.Combine(Path.GetTempPath(),"Feidi-"+Guid.NewGuid().ToString("N")+".part");
        bool own=false;
        try{
            string ext;
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                own=true;
                var buffer=new byte[65536];
                for(;;){
                    token.ThrowIfCancellationRequested();
                    int n=Int32BE(reader);
                    if(n==0)break;
                    if(n<0||n>buffer.Length||file.Length+n>96L*1024*1024)throw new InvalidDataException();
                    while(n>0){
                        int count=reader.Read(buffer,0,n);
                        if(count<=0)throw new EndOfStreamException();
                        file.Write(buffer,0,count);n-=count;
                    }
                }
                byte[] expected=reader.ReadBytes(32);
                if(expected.Length!=32||stream.ReadByte()!=-1)throw new InvalidDataException();
                ext=Extension(file);file.Position=0;
                string hash=PhotoOriginal.Digest(file);
                if(hash!=BitConverter.ToString(expected).Replace("-","").ToLowerInvariant()||
                    (fixtureHash!=null&&hash!=fixtureHash))throw new InvalidDataException();
            }
            PhotoOriginal.Commit(temp,dir,"飞地-"+timestamp.ToString("yyyyMMdd-HHmmss")+ext,token);
            own=false;
        }finally{if(own)File.Delete(temp);}
    }
}

sealed class AndroidImageLink {
    const string Uri="content://cn.feidi.enclave.link";
    readonly string adb,selector,session=Guid.NewGuid().ToString("N");
    readonly CancellationToken token;
    readonly Action<string> signal;
    public AndroidImageLink(string adb,DeviceTarget target,CancellationToken token,Action<string> signal){
        if(target==null||!target.Selector.StartsWith("-s ",StringComparison.Ordinal))throw new ArgumentException();
        this.adb=adb;selector=target.Selector;this.token=token;this.signal=signal;
    }
    static void End(Process p){
        try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    Process Reader(string resource){
        token.ThrowIfCancellationRequested();
        var info=new ProcessStartInfo(adb,selector+" exec-out content read --uri "+Uri+"/"+resource){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
        var p=Process.Start(info);
        p.BeginErrorReadLine();return p;
    }
    void Command(string command){
        AdbCommand.Run(adb,selector+" shell content call --uri "+Uri+" --method "+command+" --arg "+session,2200,CancellationToken.None);
    }
    public void SetTarget(bool show){
        token.ThrowIfCancellationRequested();
        if(show)AdbCommand.Run(adb,selector+" shell am start -n cn.feidi.enclave/.Edge --es session "+session,3500,token);
        else Command("hide");
    }
    static bool ValidTicket(string ticket){return ticket!=null&&Regex.IsMatch(ticket,@"\A[0-9a-f]{32}\z");}
    public void Decline(string id){if(ValidTicket(id))Command("no"+id);}
    public void Take(string id,string dir,string fixtureHash=null){
        if(!ValidTicket(id))throw new InvalidDataException();
        bool ok=false;
        try{
            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token))
            using(var p=Reader("take/"+session+"/"+id))
            using(deadline.Token.Register(()=>End(p))){
                deadline.CancelAfter(90000);
                try{
                    ImageParcel.Save(p.StandardOutput.BaseStream,dir,DateTime.Now,deadline.Token,fixtureHash);
                    ok=true;
                }finally{End(p);}
            }
        }finally{Command((ok?"ok":"no")+id);}
    }
    // One blocked read for a connected phone with the app, no library polling.
    // Missing Android provider on a phone without Feidi is a normal condition.
    public void Listen(){
        bool connected=false;
        try{
            using(var p=Reader("listen/"+session))
            using(token.Register(()=>End(p))){
                try{
                    var stream=p.StandardOutput.BaseStream;
                    var buffer=new byte[256];var line=new StringBuilder();
                    for(int n;(n=stream.Read(buffer,0,buffer.Length))>0;){
                        token.ThrowIfCancellationRequested();
                        for(int i=0;i<n;i++){
                            byte b=buffer[i];
                            if(b==10){
                                string message=line.ToString();line.Length=0;
                                if(!connected){if(message!="FEIDI1")return;connected=true;}
                                else if(!Regex.IsMatch(message,@"\A(?:EDGE|HIDE|LIFT|END|ONE|DENIED|UNREADABLE|(?:DROP|SHARE) [0-9a-f]{32})\z"))return;
                                signal(message);
                            }else if(b<32||b>126||line.Length>=64)return;
                            else line.Append((char)b);
                        }
                    }
                }finally{End(p);}
            }
        }catch(IOException){}catch(System.ComponentModel.Win32Exception){}catch(OperationCanceledException){}
        finally{
            signal("OFF");
            if(connected)Command("close");
        }
    }
}
