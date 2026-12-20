// Hardware substitutes for the actual EnclaveEngine command loop.
using IPhoneMirror.App.Services;
using System.IO;

namespace IPhoneMirror.App.Interop
{
    internal sealed class NativeCore : IDisposable
    {
        internal const string Phone = "12345678-0000000000000001";
        internal const string OtherPhone = "12345678-0000000000000002";
        internal const string Mirror = "airplay://fixture-phone";
        internal const string OtherMirror = "airplay://fixture-other";
        private static bool HasCable => Environment.GetEnvironmentVariable("FIXTURE_USB") == "1";
        private static bool HasAppleSupport => Environment.GetEnvironmentVariable("FIXTURE_APPLE") != "missing";

        public NativeDeviceInfo[] GetDevices(bool refresh = false) => HasCable ? [
            new(Phone, "iPhone", "Fixture", UsbConnected: 1),
            new(OtherPhone, "iPhone", "Fixture", UsbConnected: 1)
        ] : [];

        internal static string Label="";
        internal static volatile int Screen;
        internal static string Scenario=>Environment.GetEnvironmentVariable("FIXTURE_BRIDGE")??"";
        internal static bool Interactive=>Scenario.StartsWith("auto_");
        public NativeDeviceInfo[] GetWirelessDevices() => Interactive && Screen!=3 ? [] : [
            new(Environment.GetEnvironmentVariable("FIXTURE_MIRROR") ?? Mirror, "iPhone", "Fixture")
        ];
        public (int ServiceInstalled, int StandardMuxAvailable, int CaptureMuxAvailable) GetEnvironment() => HasAppleSupport ? (1, 1, 0) : (0, 0, 0);
        public (bool Success, string Message) StartWirelessReceiver(string name, string path, int width, int height, int fps) {
            Label=name;
            Console.WriteLine("FIXTURE_RECEIVER");
            if(Environment.GetEnvironmentVariable("FIXTURE_BRIDGE")=="no_receiver")return (false,"Receiver failed");
            return (true, "");
        }
        public (bool Running, bool Ready) GetWirelessReceiverStatus() => (true, true);
        public void StopWirelessReceiver() { }
        public (bool Success, NativeSessionHandle Handle, string Message) CreateWirelessSession(string id, int a, int b, int c, bool d, int e) => (true, new(), "");
        public (bool Success, NativeSessionHandle Handle, string Message) CreateDeviceSession(string id, int a, int b, int c, bool d, int e)
        {
            Console.WriteLine("FIXTURE_USB_CAPTURE " + id);
            return (true, new(), "");
        }
        public static bool AttachDevicePreview(NativeSessionHandle handle, nint view) => true;
        public static void DetachDevicePreview(NativeSessionHandle handle, nint view) { }
        public (CaptureState State, uint Width, uint Height, string Message) GetDeviceSessionStatus(NativeSessionHandle handle) => (CaptureState.Streaming, 100, 200, "");
        public void StopDeviceSession(NativeSessionHandle handle) { }
        public void DestroyDeviceSession(NativeSessionHandle handle) { }
        public void Dispose() { }
    }
    internal record NativeDeviceInfo(string Udid, string Name, string ProductType, int UsbConnected = 0, int State = 0, int PairRecordPresent = 1);
    internal sealed class NativeSessionHandle;
    internal sealed class UsbDeviceRefreshDeferredException : Exception;
    internal enum CaptureState { Streaming, Error, Stopped }
}

namespace IPhoneMirror.App
{
    internal static class CaptureDriverFixture
    {
        internal static async Task<EnclaveUsbCaptureSetup.DriverReply> Run(string command, string serial, CancellationToken token)
        {
            Console.WriteLine("FIXTURE_DRIVER " + command + " " + serial);
            var scenario = Environment.GetEnvironmentVariable("FIXTURE_DRIVER_STATE");
            if (command == "diagnose")
            {
                var devices = new[] { Interop.NativeCore.Phone, Interop.NativeCore.OtherPhone }.Select(id =>
                    new EnclaveUsbCaptureSetup.DriverDevice(id.Replace("-", ""), true, scenario == "ready")).ToArray();
                return new("Result", true, Devices: scenario == "disconnected" ? devices[..1] : devices,
                    Environment: new(scenario != "apple", scenario == "ready", scenario == "ready"));
            }
            if (scenario == "wait") await Task.Delay(Timeout.Infinite, token);
            return scenario switch
            {
                "cancelled" => new("DriverFailed", false, "用户取消了 Windows 管理员授权。"),
                "failed" => new("DriverFailed", false),
                "installed" => new("Result", true),
                _ => new("Replug", false)
            };
        }
    }

    internal static class EnclaveUsbSetup
    {
        internal static async Task<string?> RunAsync(string path, string udid, bool wireless, CancellationToken token)
        {
            Console.WriteLine($"FIXTURE_SETUP {udid} WiFi={wireless}");
            if (Environment.GetEnvironmentVariable("FIXTURE_BRIDGE") == "no_trust") return "apple_device_not_trusted";
            if (Environment.GetEnvironmentVariable("FIXTURE_BRIDGE") == "wait_trust")
                await Task.Delay(Timeout.Infinite, token);
            return null;
        }
    }
}

namespace IPhoneMirror.App.Localization
{
    internal static class LocalizationService { public static void Initialize() { } }
}

namespace IPhoneMirror.App.Services
{
    internal enum UsbTouchTransport { Usb, Wireless }
    internal record TouchPoint(int Pointer, string Action, double X, double Y);
    internal record BridgeStatusEventArgs(string EventName, string Code);
    internal sealed class BridgeUserActionRequiredException(string code) : Exception { public string Code { get; } = code; }
    internal static class DiagnosticLogger
    {
        public static void Initialize() { }
        public static void ReverseControlWarning(string mode, string code) { }
    }
    internal static class RuntimeBinaryIntegrity
    {
        public static bool VerifyWirelessDirectory(string directory, out string failure) { failure = ""; return true; }
    }

    internal sealed class UsbTouchBridgeHost : IAsyncDisposable
    {
        volatile bool unlock;
        int wakes;
        System.IO.Pipes.NamedPipeClientStream? images;
        System.Threading.CancellationTokenSource? writer;
        async Task DrawScenes(System.IO.Pipes.NamedPipeClientStream pipe, CancellationToken token) {
            try {
                var scenario=Interop.NativeCore.Scenario;
                bool lockStart=scenario.StartsWith("auto_wait");
                if(lockStart) {
                    await pipe.WriteAsync(BitConverter.GetBytes(1<<29),token);
                    // A locked device can withhold all frames initially.
                    await Task.Delay(260,token);
                }
                int rendered=-1;
                byte[] image=[];
                while(!token.IsCancellationRequested) {
                    int stage=Interop.NativeCore.Screen;
                    if(stage!=rendered) {
                        var title=scenario=="auto_wrong"?"Enclave 000000":Interop.NativeCore.Label;
                        image=scenario=="auto_wait_mask"?Sample():
                            MirrorScenes.Png(stage==1 && scenario=="auto_missing"?4:stage,title);
                        rendered=stage;
                    }
                    int header=image.Length | (scenario=="auto_locked"?0:lockStart&&!unlock?1<<29:1<<30);
                    await pipe.WriteAsync(BitConverter.GetBytes(header),token);
                    await pipe.WriteAsync(image,token);
                    await Task.Delay(63,token);
                }
            } catch(Exception ex) when(ex is OperationCanceledException or IOException or ObjectDisposedException) {}
        }
        static byte[] Sample()
        {
            var image = System.Windows.Media.Imaging.BitmapSource.Create(100,200,96,96,
                System.Windows.Media.PixelFormats.Bgra32,null,new byte[80000],400);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
            using var buffer = new System.IO.MemoryStream();
            png.Save(buffer);
            return buffer.ToArray();
        }
        public event EventHandler<BridgeStatusEventArgs>? StatusChanged;
        public bool IsReady { get; private set; }
        public string? LastErrorCode { get; private set; }
        public Task StartAsync(UsbTouchTransport transport, string udid, string path, CancellationToken token)
        {
            Console.WriteLine($"FIXTURE_BRIDGE {transport} {udid}");
            switch (Environment.GetEnvironmentVariable("FIXTURE_BRIDGE"))
            {
                case "consent" when transport == UsbTouchTransport.Usb:
                    throw new BridgeUserActionRequiredException("developer_mode_revealed");
                  case "image_download":
                      LastErrorCode = "developer_image_download_failed";
                      throw new InvalidOperationException();
                  case "service":
                      LastErrorCode = "remote_control_service_unavailable";
                      throw new InvalidOperationException();
                  case "not_ready":
                      LastErrorCode = "bridge_runtime_invalid";
                      return Task.CompletedTask;
                case "wait":
                    return Task.Delay(Timeout.Infinite, token);
                case "no_pairing" when transport == UsbTouchTransport.Wireless:
                    LastErrorCode = "wireless_remote_pairing_required";
                    StatusChanged?.Invoke(this, new("error", LastErrorCode));
                    throw new InvalidOperationException();
            }
            if (Environment.GetEnvironmentVariable("ENCLAVE_DISPLAY_PIPE") is { } name) {
                if (transport != UsbTouchTransport.Wireless) throw new Exception("Unexpected display route.");
                var behavior = Environment.GetEnvironmentVariable("FIXTURE_BRIDGE");
                if (behavior != "no_image") {
                    images = new(".", name, System.IO.Pipes.PipeDirection.Out);
                    images.Connect(1500);
                    if(Interop.NativeCore.Interactive) {
                        if(Environment.GetEnvironmentVariable("ENCLAVE_ONE_TAP")!="1")throw new Exception("Unauthorised auto route");
                        writer=new();
                        var target=images;
                        var writing=writer.Token;
                        _=Task.Run(()=>DrawScenes(target,writing));
                        IsReady=true;return Task.CompletedTask;
                    }
                    var sample = Sample();
                    images.Write(BitConverter.GetBytes(behavior == "giant" ? int.MaxValue : sample.Length));
                    if (behavior != "giant") images.Write(sample);
                    if (behavior == "lost") {
                        var stream = images;
                        _ = Task.Run(() => { stream.WaitForPipeDrain(); stream.Dispose(); });
                    }
                }
            }
            IsReady = true;
            LastErrorCode = null;
            return Task.CompletedTask;
        }
        public Task StopAsync() { writer?.Cancel();writer?.Dispose();writer=null;images?.Dispose(); images=null; IsReady = false; return Task.CompletedTask; }
        public Task SendTouchBatchAsync(IReadOnlyList<TouchPoint> points, long timestamp, long sequence, CancellationToken token)
        {
            foreach (var point in points) {
                Console.WriteLine(FormattableString.Invariant($"FIXTURE_TOUCH {point.Action} {point.X:F4} {point.Y:F4}"));
                if(point.Action=="up" && Interop.NativeCore.Interactive) {
                    var x=point.X;var y=point.Y;
                    int stage=Interop.NativeCore.Screen;
                    if(stage==0 && x>.83 && Math.Abs(y-.30)<.01 ||
                       stage==1 && Math.Abs(x-.39)<.02 && Math.Abs(y-.587)<.02 ||
                       stage==2 && x>.19 && x<.56 && Math.Abs(y-.48)<.02)
                        Interop.NativeCore.Screen=stage+1;
                }
            }
            return Task.CompletedTask;
        }
        public Task SendButtonAsync(ushort page, ushort usage, string state, CancellationToken token)
        {
            if(Interop.NativeCore.Scenario.StartsWith("auto_wait")&&state=="down"&&++wakes>1)
                Console.WriteLine("ERROR repeated wake");
            Console.WriteLine("FIXTURE_BUTTON " + state + $" {page} {usage}"); return Task.CompletedTask;
        }
        public Task SendKeyboardAsync(IReadOnlyCollection<byte> usages, CancellationToken token) {
            // An arbitrary user key simulates a subsequent unlock notification.
            // No passcode or key value is recorded.
            if(Interop.NativeCore.Scenario.StartsWith("auto_wait") && usages.Count>0) {
                if(Interop.NativeCore.Scenario=="auto_wait_mask")Console.WriteLine("ERROR input without visible content");
                Console.WriteLine("FIXTURE_KEY");
                unlock=true;
            }
            return Task.CompletedTask;
        }
        public ValueTask DisposeAsync() => new(StopAsync());
    }

    internal record BluetoothClientInfo(string Id, string DisplayName) { public string Name => DisplayName; }
    internal sealed class BluetoothHidMouseService : IAsyncDisposable
    {
        private bool running;
        public bool IsConnected => running && TargetClientId != "";
        public string TargetClientId { get; private set; } = "";
        public Task<bool> StartAsync(string id, string name, CancellationToken cancellationToken) { running = true; return Task.FromResult(true); }
        public Task<bool> BindTargetClientAsync(string id) { TargetClientId = id; return Task.FromResult(running); }
        public Task<IReadOnlyList<BluetoothClientInfo>> GetSubscribedClientInfosAsync() => Task.FromResult<IReadOnlyList<BluetoothClientInfo>>([new("ble-fixture", "Fixture")]);
        public Task StopAsync() { running = false; TargetClientId = ""; return Task.CompletedTask; }
        public Task ReleaseAllAsync() => Task.CompletedTask;
        public Task SendMouseAsync(int dx, int dy, byte buttons, int wheel) { Console.WriteLine("FIXTURE_BLE"); return Task.CompletedTask; }
        public Task SendKeyboardAsync(byte modifier, byte[] keys) => Task.CompletedTask;
        public Task SendIphoneSystemShortcutAsync(int key) => Task.CompletedTask;
        public Task SendIphoneAppSwitcherAsync() => Task.CompletedTask;
        public ValueTask DisposeAsync() => new(StopAsync());
    }
}
