using System;
using System.Collections.Generic;

static class AppleSupportSetupTests {
    static int Main() {
        try {
            StoreFlow();
            CheckRun("ready",false,0,0,"mux;driver");
            CheckRun("clean",false,0,0,"mux;driver;prepare-service;prepare-driver;install-service;install-driver;mux;driver");
            CheckRun("service-only",false,0,0,"mux;driver;prepare-driver;install-driver;mux;driver");
            CheckRun("driver-only",false,0,0,"mux;driver;prepare-service;install-service;mux;driver");
            CheckRun("service-cancelled",false,11,11,"mux;driver;prepare-service;prepare-driver;install-service");
            CheckRun("driver-cancelled",false,11,11,"mux;driver;prepare-driver;install-driver");
            CheckRun("service-restart",false,10,10,"mux;driver;prepare-service;prepare-driver;install-service;install-driver");
            CheckRun("driver-restart",false,10,10,"mux;driver;prepare-driver;install-driver");
            CheckRun("no-driver-after-success",false,0,20,"mux;driver;prepare-driver;install-driver;mux;driver;mux;driver");
            CheckRun("no-mux-after-success",false,0,20,"mux;driver;prepare-service;install-service;mux;mux");
            CheckRun("service-install-failed",false,20,20,"mux;driver;prepare-service;prepare-driver;install-service");
            CheckRun("read-only",true,0,0,"mux;driver");
            CheckRun("port-conflict",false,0,20,"mux");
            Console.WriteLine("PASS: Apple setup flow, independently missing USB and usbmux, no writes in inspection, cancel/restart/failed verification.");
            return 0;
        } catch(Exception error) {Console.Error.WriteLine(error.Message);return 1;}
    }

    static void StoreFlow(){
        foreach(string scenario in new[]{"clean","existing","offline","cancel","pending","conflict","late","driver","repair","old_service","no_service","no_driver","repair_cancel"}){
            int installs=0,repairs=0,waits=0,starts=0;
            bool registered=scenario=="existing"||scenario=="repair"||scenario=="driver";
            bool driver=scenario!="driver"&&scenario!="no_driver"&&scenario!="repair_cancel";
            int result=AppleSupportSetup.EnsureDevices(()=>registered,()=>{
                installs++;
                if(scenario=="cancel")return 11;
                if(scenario=="offline")return 21;
                registered=scenario!="pending"&&scenario!="late";return 0;
            },()=>scenario=="conflict"?AppleSupportSetup.MuxState.Conflict:
                 scenario=="clean"&&!registered||scenario=="no_service"?AppleSupportSetup.MuxState.Missing:
                 scenario=="repair"&&starts==0?AppleSupportSetup.MuxState.Missing:
                 scenario=="pending"?AppleSupportSetup.MuxState.Missing:AppleSupportSetup.MuxState.Available,
                ()=>driver,()=>{repairs++;driver=scenario!="no_driver";return scenario=="repair_cancel"?11:0;},()=>{starts++;},
                ()=>{if(++waits==2&&scenario=="late")registered=true;},4);
            int expected=scenario=="offline"||scenario=="pending"?21:scenario=="cancel"||scenario=="repair_cancel"?11:
                scenario=="no_driver"||scenario=="no_service"?22:scenario=="conflict"?23:0;
            int count=scenario=="existing"||scenario=="repair"||scenario=="driver"||scenario=="conflict"?0:1;
            if(result!=expected||installs!=count||repairs!=(scenario=="driver"||scenario=="no_driver"||scenario=="repair_cancel"?1:0)||starts!=(scenario=="repair"||scenario=="no_service"?1:0))
                throw new Exception("Apple Devices lifecycle: "+scenario+" status="+result);
        }
        Console.WriteLine("PASS: Store install, registration delay, missing registration, cancel, offline, conflict, service startup and driver repair.");
    }

    static void CheckRun(string scenario,bool inspect,int installCode,int expectedCode,string expectedCalls) {
        var calls=new List<string>();
        bool mux=scenario=="ready"||scenario=="service-only"||scenario=="driver-cancelled"||
            scenario=="driver-restart"||scenario=="no-driver-after-success";
        bool driver=scenario=="ready"||scenario=="driver-only"||scenario=="no-mux-after-success";
        int result=AppleSupportSetup.RunSetup(inspect,()=>{
            calls.Add("mux");
            return scenario=="port-conflict"?AppleSupportSetup.MuxState.Conflict:
                mux?AppleSupportSetup.MuxState.Available:AppleSupportSetup.MuxState.Missing;
        },()=>{calls.Add("driver");return driver;},()=>{
            calls.Add("prepare-service");return ()=>{
                calls.Add("install-service");
                if(scenario!="no-mux-after-success")mux=true;
                return scenario.StartsWith("service-")?installCode:0;
            };
        },()=>{
            calls.Add("prepare-driver");return ()=>{
                calls.Add("install-driver");
                if(scenario!="no-driver-after-success")driver=true;
                return scenario.StartsWith("driver-")?installCode:0;
            };
        },()=>{});
        if(result!=expectedCode||string.Join(";",calls.ToArray())!=expectedCalls)
            throw new Exception("Apple setup case failed: "+scenario+" code="+result+" calls="+string.Join(";",calls.ToArray()));
    }
}
