using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;

static class IosSessionTests {
    public static int RunWorker(string[] args) {
        if(args[1]!="usb"&&args[1]!="wireless")return 2;
        if(args[2]=="light")Console.WriteLine("READY "+args[1]);
        string command;
        while((command=Console.ReadLine())!=null)if(args[3]=="2")Console.WriteLine("INPUT "+command);
        return 0;
    }
    public static void Run() {
        string worker=Assembly.GetExecutingAssembly().Location;
        foreach(var mode in new[]{ConnectionMode.Usb,ConnectionMode.Wireless}) {
            using(var session=IosSession.Start(worker,mode,false,new IntPtr(1))) {
                Wait(()=>session.Ready,"Worker did not acknowledge the selected mode");
                session.Stop();
                Wait(()=>session.Exited,"Closing parent input left the worker running");
            }
        }
        using(var session=IosSession.Start(worker,ConnectionMode.Usb,true,new IntPtr(1))) {
            session.Stop();
            Wait(()=>session.Exited,"Cancel during startup left the worker running");
            if(session.Ready)throw new Exception("Cancelled startup became ready");
        }
        Console.WriteLine("PASS: iOS mode handoff, readiness and cancellation before/after launch.");
    }
    static void Wait(Func<bool> condition,string failure) {
        var watch=Stopwatch.StartNew();
        while(!condition()) {
            if(watch.Elapsed.TotalSeconds>6)throw new Exception(failure);
            Thread.Sleep(20);
        }
    }
}
