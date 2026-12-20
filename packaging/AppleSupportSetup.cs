using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Xml;

// Elevation is limited to Windows Installer and PnPUtil, after payload verification.
static class AppleSupportSetup {
    const string AppleSigner="CN=Apple Inc., O=Apple Inc., L=Cupertino, S=California, C=US";
    const string SetupUri="https://secure-appldnld.apple.com/itunes12/142-28289-20261026-6acff6c8-72eb-4045-84eb-fd35239ac645/iTunes64Setup.exe";
    const string SetupHash="221A24203F6182B7DC0E18055B1E9338A0C3C992C7FEFE6B3BE0460CAF29DB4D";
    const string MsiHash="EADDD3584E10FB2E96740EDD3C8545B7DC59570A4F8034F04BD2B71B8236C5A1";
    const long SetupBytes=202558432, MsiBytes=34398208;
    const string MsiName="AppleMobileDeviceSupport64.msi";
    // Microsoft Update Catalog: 0bc332b5-0655-4d9f-94a2-c338e31ea4b7 (AMD64).
    const string DriverUri="https://catalog.s.download.windowsupdate.com/d/msdownload/update/driver/drvs/2023/10/5fb262ea-d52d-46a7-9361-f3260ba57a1a_3e8075a4dded0a795131f82285e2f1a06525ebc2.cab";
    const string DriverHash="8AE3B3001E3733F24EF0178F149C6534F94E57D16E8A0D75647AB979E03151CA";
    const long DriverBytes=99260;
    const string DriverSigner="CN=Microsoft Windows Hardware Compatibility Publisher, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";
    const string DriverCatalogHash="775E43292702903D1F3991B655DDE23CCB378052D28F7E0E8F89E2F4580A7387";
    const long DriverCatalogBytes=23286;
    static readonly string[] DriverFiles={"AppleUsb.inf","appleusb.cat","AppleKmdfFilter.sys","AppleLowerFilter.sys","AppleUsbFilter.dll"};

    internal enum MuxState { Missing, Available, Conflict }

    const string Family="AppleInc.AppleDevices_nzyj5cx40ttqa";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint chars,IntPtr buffer);
    static bool Registered(){
        uint count=0,chars=0;
        int result=GetPackagesByPackageFamily(Family,ref count,IntPtr.Zero,ref chars,IntPtr.Zero);
        if(result!=0&&result!=122)throw new Win32Exception(result);
        return count>0;
    }
    static int InstallDevices(){
        // Use the current user's App Installer alias. Never look up a binary in the working directory.
        string alias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft","WindowsApps","winget.exe");
        if(!File.Exists(alias))return 21;
        var start=new ProcessStartInfo(alias,"install --id 9NP83LWLPZ9K --exact --source msstore --no-upgrade --silent "+
            "--accept-source-agreements --accept-package-agreements --disable-interactivity"){
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        };
        try {
            using(var process=Process.Start(start)){
                process.BeginOutputReadLine();process.BeginErrorReadLine();
                if(!process.WaitForExit(300000))return Report("store_pending",21);
                int result=process.ExitCode;
                if(result==0||Registered())return 0;
                if(result==1223||result==1602||result==unchecked((int)0x800704C7))return 11;
                return Report("store_error CODE="+result.ToString("X8",CultureInfo.InvariantCulture),21);
            }
        } catch(Win32Exception){return 21;}
    }
    static void OpenDevices(){
        try {
            using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(
                  Environment.SpecialFolder.Windows),"explorer.exe"),@"shell:AppsFolder\"+Family+"!App"){
                  UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory})){}
        } catch(Win32Exception){}
    }
    internal static int EnsureDevices(Func<bool> registered,Func<int> install,Func<MuxState> probe,Func<bool> driver,
        Func<int> repairDriver,Action open,Action wait,int attempts=16){
        if(probe()==MuxState.Conflict)return Report("port_conflict",23);
        if(!registered()){
            int code=install();
            if(code!=0)return Report(code==11?"cancelled":"store_unavailable",code);
            for(int i=0;i<attempts&&!registered();i++)wait();
            if(!registered())return Report("store_not_registered",21);
        }
        bool launched=false;
        for(int i=0;i<attempts;i++){
            var state=probe();
            if(state==MuxState.Conflict)return Report("port_conflict",23);
            if(state==MuxState.Available&&driver())return Report("devices_ready",0);
            if(!launched&&state==MuxState.Missing&&i>=1){open();launched=true;}
            wait();
        }
        if(probe()==MuxState.Conflict)return Report("port_conflict",23);
        if(!driver()){
            int code=repairDriver();
            if(code!=0)return code;
        }
        return driver()&&probe()==MuxState.Available?Report("devices_ready",0):Report("devices_connection_pending",22);
    }

    static int Main(string[] args) {
        bool verifyApple=args.Length==2&&args[0]=="--verify-package";
        bool verifyDriver=args.Length==2&&args[0]=="--verify-driver";
        bool checkOnly=args.Length==1&&args[0]=="--check-installed";
        bool devices=args.Length==1&&args[0]=="--install-devices";
        if(args.Length!=0&&!verifyApple&&!verifyDriver&&!checkOnly&&!devices)return 2;
        string stage="detect",work=null;
        var locks=new List<FileStream>();
        Func<string> workspace=()=>{
            if(work==null) {
                work=Path.Combine(Path.GetFullPath(Path.GetTempPath()),"EnclaveAppleSupport-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
            }
            return work;
        };
        try {
            Func<Func<int>> prepareService=()=>{
                if(!verifyApple) {
                    var existing=FindInstalledService();
                    if(existing!=null)return ()=>{
                        stage="start_existing_service";
                        return RunElevated("sc.exe","start "+Quote(existing));
                    };
                }
                string folder=workspace(),setup;
                stage="download_service";
                if(verifyApple)setup=Path.GetFullPath(args[1]);
                else {
                    setup=Path.Combine(folder,"iTunes64Setup.exe");
                    Download(SetupUri,setup,SetupBytes);
                }
                stage="verify_service";
                using(OpenVerified(setup,SetupHash,SetupBytes,AppleSigner))Extract(setup,folder,MsiName);
                string msi=Path.Combine(folder,MsiName);
                locks.Add(OpenVerified(msi,MsiHash,MsiBytes,AppleSigner));
                return ()=>{
                    stage="install_service";
                    return RunElevated("msiexec.exe","/i "+Quote(msi)+" /quiet /norestart");
                };
            };
            Func<Func<int>> prepareDriver=()=>{
                string folder=workspace(),cab;
                stage="download_driver";
                if(verifyDriver)cab=Path.GetFullPath(args[1]);
                else {
                    cab=Path.Combine(folder,"AppleUsb.cab");
                    Download(DriverUri,cab,DriverBytes);
                }
                stage="verify_driver";
                using(OpenVerified(cab,DriverHash,DriverBytes,null))Extract(cab,folder,string.Join(" ",DriverFiles));
                string catalog=Path.Combine(folder,"appleusb.cat");
                locks.Add(OpenVerified(catalog,DriverCatalogHash,DriverCatalogBytes,DriverSigner));
                foreach(string file in DriverFiles)if(file!="appleusb.cat")locks.Add(OpenLocked(Path.Combine(folder,file)));
                return ()=>{
                    stage="install_driver";
                    // Stage the driver even if no iPhone is plugged in. Windows binds it on enumeration.
                    return RunElevated("pnputil.exe","/add-driver "+Quote(Path.Combine(folder,"AppleUsb.inf")));
                };
            };
            if(verifyApple){prepareService();return Report("verified_only",0);}
            if(verifyDriver){prepareDriver();return Report("driver_verified_only",0);}
            if(checkOnly)Console.WriteLine("APPLE_DEVICES="+(Registered()?"registered":"missing"));
            if(devices){
                stage="store";
                return EnsureDevices(Registered,InstallDevices,ProbeMux,HasAppleDriver,()=>prepareDriver()(),
                    OpenDevices,()=>Thread.Sleep(500));
            }
            return RunSetup(checkOnly,ProbeMux,HasAppleDriver,prepareService,prepareDriver,()=>Thread.Sleep(300),20);
        } catch(Exception error) {
            return Report("failed STAGE="+stage+" TYPE="+error.GetType().Name,
                devices&&stage.EndsWith("_driver",StringComparison.Ordinal)?24:20);
        } finally {
            foreach(var file in locks)file.Dispose();
            if(work!=null)try {
                var temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
                if(string.Equals(Path.GetDirectoryName(work),temp,StringComparison.OrdinalIgnoreCase)&&
                    Path.GetFileName(work).StartsWith("EnclaveAppleSupport-",StringComparison.Ordinal)&&
                    (File.GetAttributes(work)&FileAttributes.ReparsePoint)==0)Directory.Delete(work,true);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }

    internal static int RunSetup(bool inspectOnly,Func<MuxState> probeMux,Func<bool> hasDriver,Func<Func<int>> prepareService,
        Func<Func<int>> prepareDriver,Action wait,int attempts=2) {
        var mux=probeMux();
        if(mux==MuxState.Conflict)return Report("port_conflict",20);
        bool driver=hasDriver();
        if(mux==MuxState.Available&&driver)return Report("already_installed",0);
        if(inspectOnly)return Report("not_ready MUX="+mux+" USB_DRIVER="+driver,0);

        var installService=mux==MuxState.Missing?prepareService():null;
        var installDriver=driver?null:prepareDriver();
        int serviceCode=installService==null?0:installService();
        if(serviceCode!=0&&serviceCode!=10)return serviceCode;
        int driverCode=installDriver==null?0:installDriver();
        if(driverCode!=0&&driverCode!=10)return driverCode;
        if(serviceCode==10||driverCode==10)return Report("restart_required",10);
        for(int attempt=0;attempt<attempts;attempt++) {
            mux=probeMux();
            if(mux==MuxState.Conflict)return Report("port_conflict",20);
            if(mux==MuxState.Available&&hasDriver())return Report("installed",0);
            if(attempt+1<attempts)wait();
        }
        return Report("not_ready_after_install MUX="+mux,20);
    }

    static void Extract(string archive,string work,string entries) {
        var tar=Path.Combine(Environment.SystemDirectory,"tar.exe");
        using(var process=Process.Start(new ProcessStartInfo(tar,"-xf "+Quote(archive)+" -C "+Quote(work)+" "+entries) {
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=work
        })) {
            if(!process.WaitForExit(30000)){process.Kill();process.WaitForExit(3000);throw new IOException();}
            if(process.ExitCode!=0)throw new IOException();
        }
    }

    static int RunElevated(string program,string arguments) {
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,program),arguments) {
            UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory
        };
        int code;
        try { using(var process=Process.Start(start)){process.WaitForExit();code=process.ExitCode;} }
        catch(Win32Exception error){if(error.NativeErrorCode==1223)return Report("cancelled",11);throw;}
        if(code==0)return 0;
        if(program=="sc.exe"&&code==1056)return 0; // An existing service started concurrently.
        if(code==1641||code==3010)return 10;
        if(code==1223||code==1602)return Report("cancelled",11);
        return Report("install_failed TOOL="+program+" CODE="+code.ToString(CultureInfo.InvariantCulture),20);
    }

    static string FindInstalledService() {
        foreach(string name in new[]{"Apple Mobile Device Service","AppleMobileDeviceService"})
            using(var entry=new ServiceController(name)) {
                try { var status=entry.Status; return name; }
                catch(InvalidOperationException error) {
                    var detail=error.InnerException as Win32Exception;
                    if(detail==null||detail.NativeErrorCode!=1060)throw;
                }
            }
        return null;
    }

    static bool HasAppleDriver() {
        var repository=Path.Combine(Environment.SystemDirectory,"DriverStore","FileRepository");
        foreach(string inf in new[]{"appleusb.inf","usbaapl64.inf"}) {
            foreach(string folder in Directory.EnumerateDirectories(repository,inf+"_amd64_*")) {
                if(File.Exists(Path.Combine(folder,inf)))return true;
            }
        }
        return false;
    }

    static int Report(string state,int code){Console.WriteLine("APPLE_SUPPORT="+state);return code;}
    static string Quote(string path){return "\""+path+"\"";}

    static MuxState ProbeMux() {
        // Read-only ListDevices handshake. Availability does not depend on a connected phone.
        bool connected=false;
        using(var client=new TcpClient(AddressFamily.InterNetwork))try {
            var result=client.ConnectAsync(IPAddress.Loopback,27015);
            if(!result.Wait(900))return MuxState.Missing;
            connected=true;
            var payload=Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><plist version=\"1.0\"><dict><key>MessageType</key><string>ListDevices</string><key>ProgName</key><string>Enclave</string><key>kLibUSBMuxVersion</key><integer>3</integer></dict></plist>");
            var watch=Stopwatch.StartNew();
            using(var stream=client.GetStream())using(var header=new BinaryWriter(stream)) {
                stream.WriteTimeout=900;
                header.Write(payload.Length+16);header.Write(1);header.Write(8);header.Write(1);header.Write(payload);header.Flush();
                var buffer=new byte[16];ReadExactly(stream,buffer,watch);
                int length=BitConverter.ToInt32(buffer,0);
                if(length<=16||length>1024*1024||BitConverter.ToInt32(buffer,4)!=1||BitConverter.ToInt32(buffer,8)!=8||BitConverter.ToInt32(buffer,12)!=1)return MuxState.Conflict;
                var body=new byte[length-16];ReadExactly(stream,body,watch);
                using(var bytes=new MemoryStream(body,false))
                using(var reader=XmlReader.Create(bytes,new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=1024*1024})) {
                    var document=new XmlDocument{XmlResolver=null};document.Load(reader);
                    return document.SelectSingleNode("/plist/dict/key[text()='DeviceList']/following-sibling::*[1][self::array]")!=null?MuxState.Available:MuxState.Conflict;
                }
            }
        } catch(AggregateException) {return MuxState.Missing;}
        catch(IOException) {return connected?MuxState.Conflict:MuxState.Missing;}
        catch(XmlException) {return MuxState.Conflict;}
    }
    static void ReadExactly(NetworkStream stream,byte[] buffer,Stopwatch watch) {
        for(int offset=0;offset<buffer.Length;) {
            var time=1400-(int)watch.ElapsedMilliseconds;
            if(time<=0)throw new IOException();
            stream.ReadTimeout=time;int count=stream.Read(buffer,offset,buffer.Length-offset);
            if(count==0)throw new IOException();
            offset+=count;
        }
    }

    static void Download(string uri,string destination,long length) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create(uri);
        request.AllowAutoRedirect=false;request.Timeout=15000;request.ReadWriteTimeout=15000;
        var watch=Stopwatch.StartNew();
        using(var reply=(HttpWebResponse)request.GetResponse()) {
            if(reply.StatusCode!=HttpStatusCode.OK||(reply.ContentLength>=0&&reply.ContentLength!=length))throw new IOException();
            using(var input=reply.GetResponseStream())using(var file=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                var buffer=new byte[128*1024];
                for(int read;(read=input.Read(buffer,0,buffer.Length))>0;) {
                    if(watch.Elapsed.TotalSeconds>180||file.Length+read>length)throw new IOException();
                    file.Write(buffer,0,read);
                }
                if(file.Length!=length)throw new IOException();
            }
        }
    }

    static FileStream OpenLocked(string path) {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
    }
    static FileStream OpenVerified(string path,string hash,long length,string expectedSigner) {
        var file=OpenLocked(path);
        try {
            if(file.Length!=length)throw new IOException();
            using(var sha=SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=hash)throw new CryptographicException();
            if(expectedSigner!=null) {
                VerifyAuthenticode(path,file.SafeFileHandle.DangerousGetHandle());
                using(var signer=new X509Certificate2(X509Certificate.CreateFromSignedFile(path)))if(signer.Subject!=expectedSigner)throw new CryptographicException();
            }
            return file;
        } catch {file.Dispose();throw;}
    }
    static void VerifyAuthenticode(string path,IntPtr handle) {
        var pathPointer=Marshal.StringToCoTaskMemUni(path);
        var info=new TrustFile{Size=Marshal.SizeOf(typeof(TrustFile)),Path=pathPointer,File=handle};
        var pointer=Marshal.AllocHGlobal(info.Size);
        var data=new TrustData{Size=Marshal.SizeOf(typeof(TrustData)),UiChoice=2,Revocation=1,Union=1,Info=pointer,StateAction=1};
        var policy=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        try {
            Marshal.StructureToPtr(info,pointer,false);
            if(WinVerifyTrust(new IntPtr(-1),ref policy,ref data)!=0)throw new CryptographicException();
        } finally {
            if(data.State!=IntPtr.Zero){data.StateAction=2;WinVerifyTrust(new IntPtr(-1),ref policy,ref data);}
            Marshal.FreeHGlobal(pointer);Marshal.FreeCoTaskMem(pathPointer);
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct TrustFile { public int Size;public IntPtr Path,File,Subject; }
    [StructLayout(LayoutKind.Sequential)] struct TrustData {
        public int Size;public IntPtr PolicyData,SipData;public int UiChoice,Revocation,Union;public IntPtr Info;
        public int StateAction;public IntPtr State,Url;public int Flags,Context;public IntPtr Signature;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)] static extern int WinVerifyTrust(IntPtr hwnd,ref Guid policy,ref TrustData data);
}
