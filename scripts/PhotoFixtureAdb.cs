// Test double only. It never issues a system command or connects to a phone.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

static class PhotoFixtureAdb {
    static void Int32BE(Stream s,int n){
        for(int i=24;i>=0;i-=8)s.WriteByte((byte)(n>>i));
    }
    static int ImageLink(string[] args,string mode){
        Console.Out.NewLine="\n"; // match Android exec-out framing
        string uid=new string('f',32);
        if(args[2]=="shell"){
            string method=args[Array.IndexOf(args,"--method")+1];
            File.AppendAllText("imageRequests",method=="ok"+uid?"A":method=="no"+uid?"N":"C");return 0;
        }
        if(args[6].Contains("/listen/")){
            Console.WriteLine("FEIDI1");
            if(mode!="send"&&mode!="unsolicited"){
                // Start the Android drop target only for the matching session.
                string ticket=args[6].Substring(args[6].LastIndexOf('/')+1);
                if(!WaitForSignal("edge-"+ticket))return 8;
                Console.WriteLine("EDGE");
                if(!WaitForSignal("hold"))return 8;
                if(mode!="nolift")Console.WriteLine("LIFT");
                if(!WaitForSignal("release"))return 8;
            }
            Console.WriteLine((mode=="send"?"SHARE ":"DROP ")+uid);
            Console.WriteLine("END");
            System.Threading.Thread.Sleep(12000);return 0;
        }
        if(!args[6].Contains("/take/")||!args[6].EndsWith("/"+uid))return 7;
        File.AppendAllText("imageRequests","T");
        var stream=Console.OpenStandardOutput();
        byte[] data=File.ReadAllBytes("fixture.png");
        Int32BE(stream,0x46444931);
        for(int pos=0;pos<data.Length;pos+=65536){
            int n=Math.Min(65536,data.Length-pos);
            Int32BE(stream,n);stream.Write(data,pos,n);
        }
        Int32BE(stream,0);using(var sha=SHA256.Create()){stream.Write(sha.ComputeHash(data),0,32);}
        return 0;
    }
    // A failed parent must not strand this disposable mock with inherited streams.
    static bool WaitForSignal(string path){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(!File.Exists(path)){
            if(watch.ElapsedMilliseconds>15000)return false;
            System.Threading.Thread.Sleep(5);
        }
        return true;
    }
    static int Main(string[] args){
        if(args.Length<3||args[0]!="-s"||args[1]!="GRID_TEST")return 2;
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        string mode=File.ReadAllText("mode");
        if(args.Length==10&&args[2]=="shell"&&args[3]=="am"&&args[4]=="start"&&
           args[5]=="-n"&&args[6]=="cn.feidi.enclave/.Edge"&&args[7]=="--es"&&
           args[8]=="session"&&System.Text.RegularExpressions.Regex.IsMatch(args[9],"^[0-9a-f]{32}$")){
            File.WriteAllText("edge-"+args[9],"");return 0;
        }
        if(string.Join(" ",args).Contains("content://cn.feidi.enclave.link"))return ImageLink(args,mode);
        File.WriteAllText("queried","unexpected command");return 4;
    }
}
