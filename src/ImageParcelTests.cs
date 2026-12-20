using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

static class ImageParcelTests {
    static void Check(bool ok){if(!ok)throw new Exception("Unexpected image transfer result");}
    static void Header(Stream s,int value){
        for(int shift=24;shift>=0;shift-=8)s.WriteByte((byte)(value>>shift));
    }
    static byte[] Frame(byte[] bytes){
        using(var s=new MemoryStream())using(var sha=SHA256.Create()){
            Header(s,0x46444931);
            for(int pos=0;pos<bytes.Length;pos+=8192){
                int n=Math.Min(8192,bytes.Length-pos);Header(s,n);s.Write(bytes,pos,n);
            }
            Header(s,0);byte[] digest=sha.ComputeHash(bytes);s.Write(digest,0,digest.Length);
            return s.ToArray();
        }
    }
    public static void Run(){
        var root=Path.Combine(Path.GetTempPath(),"FeidiImage-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            var time=new DateTime(2026,12,20,10,11,12);
            byte[] icon;
            using(var file=typeof(ImageParcelTests).Assembly.GetManifestResourceStream("Enclave.BrandMark.png"))
            using(var mem=new MemoryStream()){file.CopyTo(mem);icon=mem.ToArray();}
            byte[] payload=Frame(icon);
            for(int i=0;i<2;i++)ImageParcel.Save(new MemoryStream(payload),root,time,CancellationToken.None);
            string hash=PhotoOriginal.Digest(new MemoryStream(icon));
            foreach(var name in new[]{"飞地-20261220-101112.png","飞地-20261220-101112 (1).png"})
                using(var file=File.OpenRead(Path.Combine(root,name)))Check(PhotoOriginal.Digest(file)==hash);
            Action<byte[],CancellationToken> reject=(b,token)=>{
                try{ImageParcel.Save(new MemoryStream(b),root,time,token);throw new Exception("Accepted malformed parcel");}
                catch(InvalidDataException){}catch(EndOfStreamException){}catch(OperationCanceledException){Check(token.IsCancellationRequested);}
                Check(Directory.GetFiles(root).Length==2);
            };
            reject(Frame(new byte[60]),CancellationToken.None);
            reject(new byte[]{70,68,73,49,0,1,0,1},CancellationToken.None);
            reject(payload,new CancellationToken(true));
            var corrupt=(byte[])payload.Clone();corrupt[24]^=1;reject(corrupt,CancellationToken.None);
            Array.Resize(ref payload,payload.Length+1);reject(payload,CancellationToken.None);
            Array.Resize(ref payload,payload.Length-2);reject(payload,CancellationToken.None);
            bool unbound=false;
            try{new AndroidImageLink("test",DeviceTarget.Usb,CancellationToken.None,m=>{});}
            catch(ArgumentException){unbound=true;}
            Check(unbound);
            Console.WriteLine("PASS: Android image framing, checksum, collision, bad signature, oversize block, cancellation, trailing data, truncation and unbound session.");
        }finally{foreach(string f in Directory.GetFiles(root))File.Delete(f);Directory.Delete(root);}
    }
}
