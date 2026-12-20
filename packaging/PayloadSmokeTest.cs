using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

// Runs beside a temporary installed copy, without opening a window or starting ADB.
static class PayloadSmokeTest {
    [STAThread] static int Main() {
        string data=Path.Combine(Path.GetTempPath(),"EnclaveInstallerPreferences-"+Guid.NewGuid().ToString("N"));
        try {
            string root=AppDomain.CurrentDomain.BaseDirectory;
            var assembly=Assembly.LoadFrom(Path.Combine(root,"飞地Enclave.exe"));
            var type=assembly.GetType("MainWindow",true);
            using(var form=(Form)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{data},null)) {
                const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
                string core=(string)type.GetField("core",fields).GetValue(form);
                if(core!=Path.Combine(root,"scrcpy-win64-v5.0.1"))throw new Exception("Core was resolved outside the installed directory");
                foreach(string file in new[]{"scrcpy.exe","scrcpy-server","adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll","SDL3.dll","avcodec-63.dll"})
                    if(!File.Exists(Path.Combine(core,file)))throw new Exception("Missing runtime file: "+file);
                if(!(bool)type.GetField("awaitingChoice",fields).GetValue(form))throw new Exception("Startup did not wait for an explicit connection choice");
                if(type.GetField("mirror",fields).GetValue(form)!=null)throw new Exception("A device process started during startup");
            }
            Console.WriteLine("PASS: installed assembly loads, resolves its own core, and waits for a connection choice.");
            return 0;
        } catch(Exception error) {Console.Error.WriteLine(error.ToString());return 1;}
        finally {
            if(Directory.Exists(data)) {
                foreach(string file in Directory.GetFiles(data))File.Delete(file);
                Directory.Delete(data);
            }
        }
    }
}
