using System;

static class UsbSessionBindingTests {
    public static void Run() {
        DeviceTarget target;
        var binding=new UsbSessionBinding();
        Assert(!binding.TryGetTarget(out target),"Unselected USB session was treated as pinned");
        binding.Observe("INFO: ADB device found:");
        binding.Observe("INFO:         (usb)  SYNTHETIC_OTHER       device  Model");
        binding.Observe("ERROR:     -->   (usb)  SYNTHETIC_ERROR       device  Model");
        Assert(!binding.TryGetTarget(out target),"Unselected or error device row created a binding");
        binding.Observe("INFO:     -->   (usb)  SYNTHETIC_A           device  Redmi Model");
        Assert(binding.TryGetTarget(out target) && target.Selector=="-s SYNTHETIC_A" && !target.IsWireless,"Official selected row did not pin the physical phone");
        var first=target;
        binding.Observe("INFO:     -->   (usb)  SYNTHETIC_A           device  Redmi Model");
        Assert(binding.TryGetTarget(out target)&&ReferenceEquals(first,target),"An unchanged USB target should be reused");
        binding.Observe("INFO:     -->   (usb)  SYNTHETIC_B           device  Other Model");
        binding.Observe("INFO:     -->   (usb)  SYNTHETIC_A           device  Redmi Model");
        Assert(!binding.TryGetTarget(out target),"Ambiguous session silently rebound to a different phone");
        foreach(string row in new [] {
            "INFO: --> (usb) SYNTHETIC_A unauthorized Model",
            "INFO: --> (tcpip) 192.0.2.1:5555 device Model",
            "INFO: --> (usb) emulator-5554 device Model",
            "INFO: --> (usb) unknown device Model",
            "INFO: --> (usb) SYNTHETIC&COMMAND device Model",
            "INFO: --> (usb) adb-SYNTHETIC-adb-tls-connect._tcp device Model",
            "INFO: --> (usb) SYNTHETIC_A:5555 device Model",
            "INFO: --> malformed"
        }) {
            var invalid=new UsbSessionBinding();invalid.Observe(row);
            invalid.Observe("INFO: --> (usb) SYNTHETIC_A device Model");
            Assert(!invalid.TryGetTarget(out target),"Malformed/nonphysical selected row did not fail closed");
        }
        var nextSession=new UsbSessionBinding();nextSession.Observe("INFO: --> (usb) SYNTHETIC_B device Model");
        Assert(nextSession.TryGetTarget(out target)&&target.Selector=="-s SYNTHETIC_B","A new independent process inherited prior ambiguity");
        Console.WriteLine("PASS: physical USB selection binding, fixed serial selector, malformed/ambiguous fail-closed and session isolation.");
    }
    static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
}
