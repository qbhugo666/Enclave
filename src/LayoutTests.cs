using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;
using System.Xml.Serialization;

class LayoutProbe : MainWindow {
    public LayoutProbe(string directory):base(directory){}
    public void ResizeRect(int edge, ref Native.Rect rect) {
        IntPtr ptr=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Native.Rect)));
        try { Marshal.StructureToPtr(rect,ptr,false);var m=Message.Create(IntPtr.Zero,0x214,new IntPtr(edge),ptr);base.WndProc(ref m);rect=(Native.Rect)Marshal.PtrToStructure(ptr,typeof(Native.Rect)); }
        finally {Marshal.FreeHGlobal(ptr);}
    }
}
class LayoutTests {
    [STAThread] static int Main(string[] args) {
        if(args.Length==4&&args[0]=="--enclave-host")return IosSessionTests.RunWorker(args);
        try{return Run();}catch(Exception error){Console.Error.WriteLine(error.GetType().Name+": "+error.Message);return 1;}
    }
    static int Run() {
        Native.SetProcessDPIAware();
        TypographyTests.Run();
        NavigationFeedbackTests.Run();
        StateTests();
        StreamPresetTests.Run();
        MirrorArgumentsTests.Run();
        UsbSessionBindingTests.Run();
        FileTransferTests.Run();
        PhotoExportTests.Run();
        ImageParcelTests.Run();
        MirrorInputPanelTests.Run();
        WindowsImeInputTests.Run();
        ScrcpyControlSessionTests.Run();
        ClipboardSyncTests.Run();
        NavigationIntegrationTests.Run();
        DiagnosticReportTests.Run();
        SessionLogStoreTests.Run();
        DiagnosticIntegrationTests.Run();
        DeviceStateTests.Run();
        ConnectionTests.Run();
        AndroidWirelessReconnectTests.Run();
        ConnectionHomeTests.Run();
        ConnectionGuideTests.Run();
        IosSessionTests.Run();
        IosWorkspaceTests.Run();
        ScreenFitTests.Run();
        string directory=Path.Combine(Path.GetTempPath(),"FeiDiKuai-test-"+Guid.NewGuid().ToString("N"));
        try {using(var f=new LayoutProbe(directory)) {
            ConnectionTests.CheckMenu(f);
            SurfaceEmbeddingTests.Run(f);
            if(f.FormBorderStyle!=FormBorderStyle.None)throw new Exception("Native title bar remains");
            var prefs=(Preferences)typeof(MainWindow).GetField("prefs",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f);
            var nav=(TableLayoutPanel)typeof(MainWindow).GetField("nav",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f);
            for(int hidden=0;hidden<2;hidden++) {
            prefs.HideNavigation=hidden==1;
            foreach(double ratio in new[]{0.45,1920.0/864,0.5625}) {
                prefs.Aspect=ratio;
                for(int edge=1;edge<=8;edge++) {
                    var r=new Native.Rect{Left=100,Top=100,Right=560,Bottom=780};f.ResizeRect(edge,ref r);
                    var title=(Panel)typeof(MainWindow).GetField("titleBar",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f);
                    double expected=(r.Bottom-r.Top-f.Padding.Vertical)*ratio;
                    if(Math.Abs((r.Right-r.Left-f.Padding.Horizontal)-expected)>2.6)throw new Exception("Aspect mismatch "+edge);
                }
            }
            }
            prefs.HideNavigation=false;nav.Height=42;
            int height=f.Height;
            var palette=typeof(MainWindow).GetMethod("ApplyPalette",BindingFlags.NonPublic|BindingFlags.Instance);
            prefs.DarkMode=true;Theme.Dark=true;palette.Invoke(f,null);
            if(f.BackColor!=System.Drawing.Color.FromArgb(17,17,17))throw new Exception("Night palette not applied");
            var toggle=typeof(MainWindow).GetMethod("ToggleNavigation",BindingFlags.NonPublic|BindingFlags.Instance);
            toggle.Invoke(f,null);
            if(!prefs.HideNavigation || f.Height!=height)throw new Exception("Hiding navigation changed viewport size");
            using(var input=File.OpenRead(Path.Combine(directory,"settings.xml"))) {
                var stored=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(input);
                if(!stored.HideNavigation || !stored.DarkMode)throw new Exception("Navigation/theme preference not saved");
            }
            prefs.DarkMode=false;Theme.Dark=false;palette.Invoke(f,null);
            if(f.BackColor!=System.Drawing.Color.FromArgb(247,247,245))throw new Exception("Light palette not restored");
            toggle.Invoke(f,null);
            if(prefs.HideNavigation || f.Height!=height)throw new Exception("Navigation restore failed");
            EdgeGeometryTests.Run(f);
            Console.WriteLine("PASS: 48 resize cases, navigation toggle/restore and preference persistence.");
        }} finally {
            string settings=Path.Combine(directory,"settings.xml");if(File.Exists(settings))File.Delete(settings);
            if(Directory.Exists(directory))Directory.Delete(directory);
        }
        // This check runs the normal message loop. ApplicationExit releases the private font.
        ConnectionHomeTests.WirelessSetupFlow();
        return 0;
    }
    static void StateTests() {
        AssertState(null,DisplayState.Unknown);
        AssertState("permission denied",DisplayState.Unknown);
        AssertState("mWakefulness=Asleep\nKeyguardServiceDelegate\n showing=true",DisplayState.Asleep);
        AssertState("  mWakefulness=Dozing\nmWakefulness=3\nKeyguardServiceDelegate\n showing=true",DisplayState.Asleep);
        AssertState("mWakefulness=Awake\nKeyguardServiceDelegate\n showing=true",DisplayState.Awake);
        AssertState("mWakefulness=Awake\nKeyguardServiceDelegate\n showing=false",DisplayState.Awake);
        AssertState("mWakefulness=Dreaming\notherWindow showing=true",DisplayState.Awake);
        AssertState("mWakefulness=Asleep\notherWindow showing=true",DisplayState.Asleep);
        AssertState("mWakefulness=Unknown\n",DisplayState.Unknown);
        using(var input=new StringReader("<Preferences><LargeButtons>true</LargeButtons><Quality>2</Quality></Preferences>")) {
            var p=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(input);
            if(p.HideNavigation || p.Quality!=2 || p.DarkMode || p.FrameRate!=120)throw new Exception("Legacy preferences migration failed");
        }
        Console.WriteLine("PASS: 9 device-state cases and legacy configuration migration.");
    }
    static void AssertState(string input,DisplayState display) {
        var state=DeviceState.Parse(input);if(state.Display!=display)throw new Exception("Device state parse mismatch");
    }
}
