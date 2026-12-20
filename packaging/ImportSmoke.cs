using System;
using System.IO;
using System.Reflection;

static class ImportSmoke {
    static int Main(string[] args) {
        var root=AppDomain.CurrentDomain.BaseDirectory;
        var app=Assembly.LoadFrom(Path.Combine(root,"飞地Enclave.exe"));
        var type=app.GetType("IosRuntimeImport",true);
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
        var method=type.GetMethod("Import",flags);
        string ios=Path.Combine(root,"components","ios");
        if((string)app.GetType("Program",true).GetField("ProfileName",flags).GetRawConstantValue()!="FeiDiKuai.Public")
            throw new Exception("Unexpected public profile.");
        if((bool)type.GetMethod("Ready",flags).Invoke(null,new object[]{ios}))throw new Exception("Importer initially ready");
        try{
            method.Invoke(null,new object[]{Path.Combine(root,"飞地.apk"),ios});
            throw new Exception("Non-runtime input accepted.");
        } catch(TargetInvocationException e){if(!(e.InnerException is InvalidDataException))throw;}
        string collision=Path.Combine(ios,"libusb0.dll");
        File.WriteAllText(collision,"user file");
        try{method.Invoke(null,new object[]{args[0],ios});throw new Exception("Conflict accepted");}
        catch(TargetInvocationException e){if(!(e.InnerException is IOException))throw;}
        if(File.ReadAllText(collision)!="user file"||File.Exists(Path.Combine(ios,"iPhoneMirror.Driver.exe"))||
           File.Exists(Path.Combine(ios,"import-pre4.complete")))throw new Exception("Partial import");
        File.Delete(collision);
        int count=(int)method.Invoke(null,new object[]{args[0],ios});
        if(count<100||!(bool)type.GetMethod("Ready",flags).Invoke(null,new object[]{ios})||
           (int)method.Invoke(null,new object[]{args[0],ios})!=0)throw new Exception("Missing runtime or non-idempotent import");
        Console.WriteLine("PASS: wrong input rejected, conflict rolled back, local ZIP imported ({0} files), repeat is a no-op.",count);
        return 0;
    }
}
