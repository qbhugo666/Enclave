using System;

static class DeviceStateTests {
    public static void Run() {
        var cancelled=new System.Threading.CancellationToken(true);
        if(DeviceCommands.ReadCorners("missing-adb",DeviceTarget.Usb,cancelled)!=null||DeviceCommands.Wake("missing-adb",DeviceTarget.Usb,cancelled))
            throw new Exception("Cancelled state work reported success");
        var frame=new DeviceStateSession.StateResponseFrame();
        if(frame.Push("mWakefulness=Asleep") || frame.Push("__FDK_STATE_END__") || frame.State!=null)
            throw new Exception("Unframed state was accepted");
        frame.Push("__FDK_STATE_BEGIN__");frame.Push("mWakefulness=Asleep");
        frame.Push("__FDK_STATE_BEGIN__"); // A new frame discards stale partial output.
        frame.Push("mWakefulness=Awake");frame.Push("KeyguardServiceDelegate");frame.Push("showing=true");
        if(!frame.Push("__FDK_STATE_END__") || frame.State.Display!=DisplayState.Awake)
            throw new Exception("State response framing failed");
        frame=new DeviceStateSession.StateResponseFrame();
        frame.Push("__FDK_STATE_BEGIN__");frame.Push("permission denied");frame.Push("__FDK_STATE_END__");
        if(frame.State.Display!=DisplayState.Unknown)
            throw new Exception("Failed query was reported as a screen state");
        using(var session=new DeviceStateSession("missing-adb-for-disposal-test.exe")) {
            session.Dispose();session.Dispose();
            if(session.ReadState().Display!=DisplayState.Unknown)throw new Exception("Disposed session accepted a query");
        }
        Console.WriteLine("PASS: response framing, partial reset, unknown output and disposed-session checks.");
    }
}
