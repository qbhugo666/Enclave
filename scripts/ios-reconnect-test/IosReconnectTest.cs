using System.Diagnostics;
using System.IO;
using System.Text;
using IPhoneMirror.App;
using IPhoneMirror.App.Interop;

internal static class IosReconnectTest
{
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(8);

    public static async Task<int> Main(string[] args)
    {
        if (args is ["--vision"]) { await MirrorScenes.Check(); return 0; }
        if (args is ["--ocr-ready"]) return Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages()==null ? 3 : 0;
        if (args is ["--enclave-host", "wireless", _, _])
            return EnclaveEngine.Main(args);
        // A new engine process for each connection, using the real stdin/stdout protocol.
        if (args is ["--fixture", var mode])
        {
            var run = typeof(EnclaveEngine).GetMethod("RunAsync", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            return await (Task<int>)run.Invoke(null, run.GetParameters().Length == 2
                ? [mode == "wireless", IntPtr.Zero]
                : [mode == "wireless", IntPtr.Zero, new EnclaveUsbCaptureSetup(CaptureDriverFixture.Run)])!;
        }
        if (args is ["--baseline", var directory]) return await VerifyOldReconnect(Path.GetFullPath(directory));
        if (args is ["--wired-only", var baseline]) { await VerifyUsbDriverFlow(baseline); return 0; }
        if (args.Length != 1 || Directory.Exists(args[0])) return 2;
        var profile = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(profile);
        await VerifyUsbDriverFlow(profile);
        await VerifyWirelessDisplay(Path.Combine(profile, "direct"));
        await MirrorScenes.Check();
        if(Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages()!=null)
            await VerifyOneTap(Path.Combine(profile,"one-tap"));

        await using (var session = await Session.Connect(profile, cable: true, bridge: "consent"))
        {
            await session.Send("TOUCH_LIST usb 1");
            await session.Expect("TOUCH_DEVICES 1 ");
            await session.Send("TOUCH_BIND 1 0");
            var failure = await session.Expect("TOUCH_ERROR 1 ");
            if (!Decode(failure).Contains("开发者模式")) throw new Exception("The phone's requested setup step was lost.");
        }
        if (File.Exists(Path.Combine(profile, "touch-bindings.json"))) throw new Exception("A failed USB attempt saved a binding.");

        foreach(var (failureMode, text) in new[]{("image_download","下载"),("service","触控服务"),("not_ready","修复飞地")})
        {
            await using var session = await Session.Connect(profile,cable:true,bridge:failureMode);
            await session.Send("TOUCH_LIST usb 1");
            await session.Expect("TOUCH_DEVICES 1 ");
            await session.Send("TOUCH_BIND 1 0");
            var failure = Decode(await session.Expect("TOUCH_ERROR 1 ", forbidden:"TOUCH_CONTROL 1 1"));
            if (!failure.Contains(text) || File.Exists(Path.Combine(profile,"touch-bindings.json")))
                throw new Exception("Failed phone was bound or recovery was generic: "+failureMode);
        }

        await using (var session = await Session.Connect(profile, cable: true, bridge: "no_trust"))
        {
            await session.Send("TOUCH_LIST usb 1");
            await session.Expect("TOUCH_DEVICES 1 ", forbidden: "FIXTURE_SETUP");
            await session.Send("TOUCH_BIND 1 1");
            await session.Expect($"FIXTURE_SETUP {NativeCore.OtherPhone} WiFi=True");
            var failure = await session.Expect("TOUCH_ERROR 1 ", forbidden: "FIXTURE_BRIDGE");
            if (!Decode(failure).Contains("信任")) throw new Exception("The required iPhone trust action was lost.");
        }
        await using (var session = await Session.Connect(profile, cable: true, bridge: "wait_trust"))
        {
            await session.Send("TOUCH_LIST usb 1");
            await session.Expect("TOUCH_DEVICES 1 ");
            await session.Send("TOUCH_BIND 1 0");
            await session.Expect($"FIXTURE_SETUP {NativeCore.Phone} WiFi=True");
            await session.Send("TOUCH_CANCEL 1");
            await session.Expect("TOUCH_CONTROL 1 0", forbidden: "FIXTURE_BRIDGE");
        }
        if (File.Exists(Path.Combine(profile, "touch-bindings.json"))) throw new Exception("Untrusted or cancelled setup saved a binding.");

        await using (var session = await Session.Connect(profile, cable: true, bridge: "wait"))
        {
            await session.Send("TOUCH_LIST usb 1");
            await session.Expect("TOUCH_DEVICES 1 ");
            await session.Send("TOUCH_BIND 1 0");
            await session.Expect("FIXTURE_BRIDGE Usb " + NativeCore.Phone);
            await session.Send("TOUCH down 0.2 0.3");
            await session.Send("TOUCH_CANCEL 1");
            await session.Expect("TOUCH_CONTROL 1 0", forbidden: "FIXTURE_TOUCH");
            await session.Send("TOUCH_LIST wireless 2");
            await session.Expect("TOUCH_ERROR 2 ", forbidden: "TOUCH_CONTROL 1 1");
        }

        await using (var session = await Session.Connect(profile, cable: true))
        {
            await session.Send("TOUCH_LIST usb 1");
            await session.Expect("TOUCH_DEVICES 1 ");
            await session.Send("TOUCH_BIND 1 1");  // Two phones with identical names. Only the chosen one can be used.
            await session.Expect($"FIXTURE_SETUP {NativeCore.OtherPhone} WiFi=True");
            await session.Expect("FIXTURE_BRIDGE Usb " + NativeCore.OtherPhone);
            await session.Expect("TOUCH_CONTROL 1 1");
            await session.Send("TOUCH down 0.2 0.6");
            await session.Send("TOUCH move 0.2 0.4");
            await session.Send("TOUCH up 0.2 0.4");
            foreach (string kind in new[]{"down","move","up"})await session.Expect("FIXTURE_TOUCH "+kind);
            await session.Send("TOUCH_CANCEL 1");
            await session.Expect("TOUCH_CONTROL 1 0");
            await session.Send("TOUCH_LIST wireless 2");
            await session.Expect("FIXTURE_BRIDGE Wireless "+NativeCore.OtherPhone);
            await session.Expect("TOUCH_CONTROL 2 1");
        }

        var file = Path.Combine(profile, "touch-bindings.json");
        var saved = await File.ReadAllTextAsync(file);
        if (!saved.Contains(NativeCore.OtherPhone) || saved.Contains(NativeCore.Mirror))
            throw new Exception("The binding did not save the selected identity as expected.");

        await using (var session = await Session.Connect(profile, cable: false))
        {
            await session.Send("TOUCH_LIST wireless 1");
            await session.Expect("FIXTURE_BRIDGE Wireless " + NativeCore.OtherPhone, forbidden: "FIXTURE_SETUP");
            await session.Expect("TOUCH_CONTROL 1 1");
            await session.Send("TOUCH down 0.25 0.3");
            await session.Send("TOUCH move 0.5 0.5");
            await session.Send("RELEASE");
            foreach (var action in new[] { "down", "move", "up" }) await session.Expect("FIXTURE_TOUCH " + action);
            await session.Send("BACK");
            await session.Expect("FIXTURE_TOUCH down 0.0070 0.5000");
            await session.Expect("FIXTURE_TOUCH move 0.0520 0.5000", forbidden: "FIXTURE_TOUCH up");
            await session.Expect("FIXTURE_TOUCH up 0.4570 0.5000");
            await session.Send("HOME");
            await session.Expect("FIXTURE_BUTTON down 12 64");
            await session.Expect("FIXTURE_BUTTON up 12 64");
            await session.Send("RECENT");
            for (int press = 0; press < 2; press++)
            {
                await session.Expect("FIXTURE_BUTTON down 12 64");
                await session.Expect("FIXTURE_BUTTON up 12 64");
            }
            await session.Send("TOUCH_CANCEL 1");
            await session.Expect("TOUCH_CONTROL 1 0");
            await session.Send("BACK");
            await session.Send("HOME");
            await session.Send("RECENT");
            await session.Send("BLUETOOTH");
            await session.Expect("CLIENTS 1 ", forbidden: "FIXTURE_");
            await session.Send("BIND 1 0");
            await session.Expect("CONTROL 1");
            await session.Send("MOUSE 2 3 1 0");
            await session.Expect("FIXTURE_BLE");
        }

        await using (var session = await Session.Connect(profile, cable: true, mirror: NativeCore.OtherMirror))
        {
            await session.Send("TOUCH_LIST wireless 1");
            await session.Expect("TOUCH_ERROR 1 ", forbidden: "FIXTURE_BRIDGE");
        }
        await using (var session = await Session.Connect(profile, cable: false, bridge: "no_pairing"))
        {
            await session.Send("TOUCH_LIST wireless 1");
            await session.Expect("FIXTURE_BRIDGE Wireless " + NativeCore.OtherPhone);
            var failure = await session.Expect("TOUCH_ERROR 1 ");
            if (!Decode(failure).Contains("插线") || !failure.EndsWith(" setup"))
                throw new Exception("Missing wireless credential did not explain the USB preparation step.");
            await session.Send("TOUCH_CANCEL 1");
            await session.Expect("TOUCH_CONTROL 1 0", forbidden: "TOUCH_ERROR 1 ");
        }

        await File.WriteAllTextAsync(file, "{\"broken\":");
        await using (var session = await Session.Connect(profile, cable: false))
        {
            await session.Send("TOUCH_LIST wireless 1");
            await session.Expect("TOUCH_ERROR 1 ", forbidden: "FIXTURE_BRIDGE");
        }

        await using (var session = new Session(profile, cable: false, mode: "usb", missingApple: true))
        {
            await session.Expect("READY usb");
            await session.Expect("APPLE_SUPPORT");
        }
        await using (var session = await Session.Connect(profile, cable: false, missingApple: true))
        {
            await session.Send("TOUCH_LIST usb 1");
            await session.Expect("APPLE_SUPPORT 1", forbidden: "FIXTURE_BRIDGE");
        }
        Console.WriteLine("PASS: real iOS command loop across process restart, cable-free lookup, chosen device identity, stale/cancelled requests, failed pairing, touch and Bluetooth, and Apple support routing.");
        return 0;
    }

    private static async Task VerifyWirelessDisplay(string profile)
    {
        Directory.CreateDirectory(profile);
        var saved = new EnclavePhoneBindings(profile);
        await using (var unavailable = new Session(profile,false,"wireless",bridge:"no_receiver",direct:true)) {
            await unavailable.Expect("DIRECT_OFFER setup",forbidden:"FIXTURE_RECEIVER");
            await unavailable.Send("AIRPLAY");
            await unavailable.Expect("ERROR ");
            await unavailable.ExpectFailedExit();
        }
        await using (var initial = new Session(profile, true, "wireless", direct:true))
        {
            await initial.Expect("DIRECT_OFFER setup", forbidden:"FIXTURE_RECEIVER");
            await initial.Send("DIRECT_SETUP 1");
            await initial.Expect("TOUCH_DEVICES 1 ");
            await initial.Send("TOUCH_BIND 1 1");
            await initial.Expect("FIXTURE_SETUP " + NativeCore.OtherPhone + " WiFi=True");
            await initial.Expect("FIXTURE_BRIDGE Usb " + NativeCore.OtherPhone);
            await initial.Expect("DIRECT_PREPARED 1");
            await initial.Expect("FIXTURE_BRIDGE Wireless " + NativeCore.OtherPhone);
            await initial.Expect("DIRECT_STREAM 1 100 200", forbidden:"FIXTURE_RECEIVER");
            await initial.Send("TOUCH down 0.2 0.3");
            await initial.Expect("FIXTURE_TOUCH down 0.2000 0.3000");
            await initial.Send("RELEASE");
            await initial.Expect("FIXTURE_TOUCH up");
        }
        if (saved.DirectTarget() != NativeCore.OtherPhone) throw new Exception("Wrong wireless target");
        await using (var again = new Session(profile, false, "wireless", direct:true))
        {
            await again.Expect("DIRECT_OFFER saved", forbidden:"FIXTURE_RECEIVER");
            await again.Send("DIRECT_START 1");
            await again.Expect("FIXTURE_BRIDGE Wireless " + NativeCore.OtherPhone, forbidden:"FIXTURE_SETUP");
            await again.Expect("DIRECT_STREAM 1 100 200");
            await again.Send("BACK"); await again.Expect("FIXTURE_TOUCH up");
            await again.Send("HOME"); await again.Expect("FIXTURE_BUTTON up 12 64");
            await again.Send("RECENT"); await again.Expect("FIXTURE_BUTTON up 12 64"); await again.Expect("FIXTURE_BUTTON up 12 64");
            await again.Send("TOUCH_CANCEL 1"); await again.Expect("TOUCH_CONTROL 1 0");
            await again.Send("DIRECT_START 2"); await again.Expect("DIRECT_STREAM 2 100 200");
            await again.Send("DIRECT_FORGET"); await again.Expect("DIRECT_OFFER setup");
        }
        if (saved.DirectTarget() != null) throw new Exception("Forget resurrected the direct target");
        saved.SaveDirectTarget(NativeCore.Phone);
        foreach (var pass in new[] { "unknown", "known", "different", "cancel" }) {
            if (pass == "different")saved.Remember(NativeCore.Mirror,NativeCore.OtherPhone);
            await using var upgrade = new Session(profile,false,"wireless",direct:true,
                mirror:pass=="cancel"?NativeCore.OtherMirror:NativeCore.Mirror);
            await upgrade.Expect("DIRECT_OFFER saved",forbidden:"FIXTURE_RECEIVER");
            await upgrade.Send("DIRECT_START 1");
            await upgrade.Expect("DIRECT_STREAM 1 100 200",forbidden:"FIXTURE_RECEIVER");
            await upgrade.Send("MIRROR_LISTEN 1");
            await upgrade.Expect("MIRROR_NOTICE 1 listening");
            if(pass is "unknown" or "cancel"){
                await upgrade.Expect("MIRROR_OPTIONS 1 1 ");
                await upgrade.Send(pass=="unknown"?"MIRROR_SELECT 1 1 0":"MIRROR_CANCEL 1");
            }
            if(pass is "unknown" or "known")
                await upgrade.Expect("MIRROR_STREAM 1 100 200", forbidden:"FIXTURE_BRIDGE");
            else await upgrade.Expect("MIRROR_NOTICE 1 "+(pass=="cancel"?"cancelled":"different"), forbidden:"MIRROR_STREAM");
            await upgrade.Send("HOME");
            await upgrade.Expect("FIXTURE_BUTTON up 12 64", forbidden:"FIXTURE_BRIDGE");
        }
        foreach (var mode in new[] {"no_image","giant","lost","no_pairing","wait"}) {
            await using var bad = new Session(profile, false, "wireless", bridge:mode,direct:true);
            await bad.Expect("DIRECT_OFFER saved", forbidden:"FIXTURE_RECEIVER");
            await bad.Send("DIRECT_START 1");
            await bad.Expect("FIXTURE_BRIDGE Wireless " + NativeCore.Phone);
            if(mode=="lost")await bad.Expect("DIRECT_STREAM 1 ");
            if(mode is "lost" or "giant" or "no_pairing")await bad.Expect("TOUCH_ERROR 1 ",forbidden:"DIRECT_STREAM");
            await bad.Send("HOME");
            await bad.Send("AIRPLAY");
            await bad.Expect("AIRPLAY_ACTIVE",forbidden:"FIXTURE_BUTTON");
            await bad.Expect("DEVICES 1 ");
            await bad.Send("SELECT 1 0");
            await bad.Expect("STREAM 100 200");
        }
        var old = new EnclavePhoneBindings(Path.Combine(profile,"old"));
        old.Remember(NativeCore.Mirror,NativeCore.Phone);
        if (old.DirectTarget()!=NativeCore.Phone)throw new Exception("Legacy binding unavailable");
        old.Remember(NativeCore.OtherMirror,NativeCore.OtherPhone);
        if (old.DirectTarget()!=null) throw new Exception("Ambiguous legacy identities");
        await File.WriteAllTextAsync(Path.Combine(profile,"wireless-target.json"),"{");
        if(saved.DirectTarget()!=null)throw new Exception("Bad identity accepted");
        Console.WriteLine("PASS: USB setup before mirroring, fresh wireless process, actual PNG pipe and decoder, input gating, navigation, stale/oversized frames, cancellation, AirPlay recovery, forget and legacy ambiguity.");
        Console.WriteLine("PASS: AirPlay upgrade without restarting touch, confirmed mapping, wrong phone rejection and cancellation.");
    }

    private static async Task VerifyOneTap(string profile)
    {
        Directory.CreateDirectory(profile);
        var saved=new EnclavePhoneBindings(profile);
        saved.SaveDirectTarget(NativeCore.Phone);
        saved.Remember(NativeCore.Mirror,NativeCore.Phone);
        foreach(var mode in new[]{"auto_wait","auto_wait_passive","auto_wait_mask","auto_wait_lostfocus"}) {
            await using var session=new Session(profile,false,"wireless",bridge:mode,direct:true);
            await session.Expect("DIRECT_OFFER saved");
            bool passive=mode=="auto_wait_passive";
            await session.Send(passive?"DIRECT_START 1 AUTO":"DIRECT_START 1 AUTO WAKE");
            await session.Expect("DIRECT_LOCKED 1",forbidden:"FIXTURE_TOUCH");
            if(!passive) {
                await session.Expect("FIXTURE_BUTTON down 12 64");
                await session.Expect("FIXTURE_BUTTON up 12 64");
                await session.Expect("AUTO_STAGE wake_requested");
            }
            if(mode=="auto_wait_mask") {
                await Task.Delay(600);
                await session.Send("KEY 0 4");
                await session.Send("TOUCH_CANCEL 1");
                await session.Expect("TOUCH_CONTROL 1 0",forbidden:"DIRECT_STREAM");
                continue;
            }
            await session.Expect("DIRECT_STREAM 1 ",forbidden:"FIXTURE_BUTTON");
            if(mode=="auto_wait_lostfocus") {
                await session.Send("RELEASE");
                await session.Expect("AUTO_STAGE interrupted",forbidden:"FIXTURE_TOUCH");
                continue;
            }
            if(!passive)await Task.Delay(2200);
            await session.Send("KEY 0 4");
            await session.Expect("FIXTURE_KEY",forbidden:"FIXTURE_TOUCH");
            await session.Send("KEY 0 0");
            await session.Expect("AUTO_STAGE unlocked",forbidden:"FIXTURE_TOUCH");
            await session.Expect("AUTO_STAGE receiver");
            await session.Expect("MIRROR_STREAM 1 ",forbidden:"FIXTURE_BRIDGE");
        }
        Console.WriteLine("PASS: one explicit wake, no wake on auto-start, masked frames, focus release, delayed user unlock and mirror resume.");
        foreach(var mode in new[]{"auto_ok","auto_interrupted","auto_cancel","auto_locked","auto_missing","auto_wrong","no_receiver"}) {
            await using var session=new Session(profile,false,"wireless",bridge:mode,direct:true);
            await session.Expect("DIRECT_OFFER saved");
            var watch=Stopwatch.StartNew();
            await session.Send("DIRECT_START 1 AUTO");
            await session.Expect("DIRECT_STREAM 1 ",forbidden:"FIXTURE_TOUCH");
            if(mode=="no_receiver") {
                await session.Send("HOME");
                await session.Expect("FIXTURE_BUTTON up",forbidden:"FIXTURE_TOUCH");
                continue;
            }
            await session.Expect("MIRROR_NOTICE 1 automatic ");
            if(mode=="auto_locked") {
                await session.Expect("MIRROR_NOTICE 1 manual ",forbidden:"FIXTURE_TOUCH");
                continue;
            }
            await session.Expect("FIXTURE_TOUCH down 0.8900 0.0020");
            // The frontend learns the aspect at the first frame. Its resulting
            // native child resize is not manual input during an edge gesture.
            if(mode=="auto_ok")await session.Send("SIZE 320 690");
            if(mode=="auto_interrupted" || mode=="auto_cancel") {
                await session.Send(mode=="auto_cancel"?"MIRROR_CANCEL 1":"HOME");
                await session.Expect("FIXTURE_TOUCH up");
                await session.Expect(mode=="auto_cancel"?"MIRROR_NOTICE 1 cancelled":"FIXTURE_BUTTON up");
                await Task.Delay(450);
                await session.Send("HOME");
                await session.Expect("FIXTURE_BUTTON up",forbidden:"FIXTURE_TOUCH");
                continue;
            }
            await session.Expect("AUTO_STAGE swipe");
            if(mode!="auto_missing")await session.Expect("AUTO_STAGE mirror");
            if(mode!="auto_ok"){
                await session.Expect("MIRROR_NOTICE 1 manual ",forbidden:"FIXTURE_TOUCH");
                continue;
            }
            await session.Expect("AUTO_STAGE receiver");
            await session.Expect("MIRROR_STREAM 1 ",forbidden:"FIXTURE_BRIDGE");
            Console.WriteLine($"PASS: known iPhone fixture from DIRECT_START to audio/video handshake, simulated {watch.ElapsedMilliseconds} ms.");
            await session.Send("HOME");
            await session.Expect("FIXTURE_BUTTON up",forbidden:"FIXTURE_BRIDGE");
        }
        Console.WriteLine("PASS: auto, missing icon/receiver, locked, user interruption, cancellation and fallback.");
    }

    private static async Task VerifyUsbDriverFlow(string profile)
    {
        var selectedSerial = NativeCore.OtherPhone.Replace("-", "");
        foreach (string state in new[] { "missing", "ready", "installed", "cancelled", "failed", "disconnected", "apple", "wait" })
        {
            await using var session = new Session(profile, cable: true, mode: "usb", driver: state);
            await session.Expect("READY usb");
            await session.Expect("DEVICES 1 ");
            int revision = 1;
            if (state == "ready")
            {
                await session.Send("SELECT 0 1");
                await session.Expect("ERROR ", forbidden: "FIXTURE_DRIVER");
                await session.Expect("DEVICES 2 ", forbidden: "FIXTURE_DRIVER");
                revision = 2;
            }
            await session.Send($"SELECT {revision} 1");
            await session.Expect("FIXTURE_DRIVER diagnose ", forbidden: "FIXTURE_USB_CAPTURE");
            if (state is not ("ready" or "disconnected" or "apple"))
            {
                await session.Expect("USB_CAPTURE_PREPARING", forbidden: "FIXTURE_USB_CAPTURE");
                await session.Expect("FIXTURE_DRIVER prepare " + selectedSerial, forbidden: "FIXTURE_USB_CAPTURE");
            }
            switch (state)
            {
                case "ready":
                case "installed":
                    await session.Expect("FIXTURE_USB_CAPTURE " + NativeCore.OtherPhone, forbidden: "FIXTURE_DRIVER prepare");
                    await session.Expect("STREAM 100 200");
                    break;
                case "apple":
                    await session.Expect("APPLE_SUPPORT", forbidden: "FIXTURE_DRIVER prepare");
                    break;
                case "wait":
                    // Closing stdin while the helper is pending must complete without starting capture.
                    break;
                default:
                    var failure = Decode(await session.Expect("ERROR ", forbidden: "FIXTURE_USB_CAPTURE"), 1);
                    var expected = state switch { "missing" => "重新插入", "cancelled" => "已取消", "disconnected" => "刚选", _ => "未能准备" };
                    if (!failure.Contains(expected)) throw new Exception("USB driver recovery did not explain " + state);
                    break;
            }
        }

        foreach (int connected in new[] { 0, 1, 2 })
        {
            int changes = 0;
            var setup = new EnclaveUsbCaptureSetup((command, serial, token) => {
                if (command == "prepare")
                {
                    if (serial != selectedSerial) throw new Exception("Installer targeted the wrong phone.");
                    changes++;
                    return Task.FromResult(new EnclaveUsbCaptureSetup.DriverReply("Replug", false));
                }
                var devices = new[] { new EnclaveUsbCaptureSetup.DriverDevice(selectedSerial, true, false),
                    new EnclaveUsbCaptureSetup.DriverDevice(NativeCore.Phone.Replace("-", ""), true, false) };
                return Task.FromResult(new EnclaveUsbCaptureSetup.DriverReply("Result", true,
                    Devices: devices[..connected], Environment: new(true, false, false)));
            });
            var inspection = await setup.PrepareAsync(null, inspectOnly: true, () => {}, CancellationToken.None);
            if (inspection != WiredDriverStatus.Ready || changes != 0) throw new Exception("Installer inspection changed a driver.");
            var prepared = await setup.PrepareAsync(null, inspectOnly: false, () => {}, CancellationToken.None);
            if (prepared != (connected == 1 ? WiredDriverStatus.Replug : WiredDriverStatus.Deferred) ||
                changes != (connected == 1 ? 1 : 0))
                throw new Exception("Installer must prepare exactly one present device or defer safely.");
        }
        Console.WriteLine("PASS: selected cable device prepares the driver before capture; readiness, replug, cancellation, missing Apple support and installer device selection.");
    }

    private static string Decode(string line, int field = 2) => Encoding.UTF8.GetString(Convert.FromBase64String(line.Split(' ')[field]));

    private static async Task<int> VerifyOldReconnect(string profile)
    {
        // Exercise the old wire protocol with a phone that is already mirroring but has no USB cable.
        await using var session = await Session.Connect(profile, cable: false);
        await session.Send("TOUCH_LIST wireless");
        var list = await session.Expect("TOUCH_DEVICES ");
        if (list.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 2)
            throw new Exception("Old implementation offered no wireless control device after unplugging USB.");
        return 0;
    }

    private sealed class Session : IAsyncDisposable
    {
        private readonly Process process;
        private int expectedExit;
        internal async Task ExpectFailedExit() {
            expectedExit = 1;
            await process.WaitForExitAsync().WaitAsync(ReplyTimeout);
        }

        internal Session(string profile, bool cable, string mode, string? bridge = null, string? mirror = null,
            bool missingApple = false, string driver = "ready",bool direct=false)
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true
            };
            start.ArgumentList.Add("--fixture");
            start.ArgumentList.Add(mode);
            start.Environment["ENCLAVE_IOS_PROFILE"] = profile;
            start.Environment["FIXTURE_USB"] = cable ? "1" : "0";
            start.Environment["FIXTURE_BRIDGE"] = bridge ?? "ready";
            start.Environment["FIXTURE_MIRROR"] = mirror ?? NativeCore.Mirror;
            start.Environment["FIXTURE_APPLE"] = missingApple ? "missing" : "ready";
            start.Environment["FIXTURE_DRIVER_STATE"] = driver;
            start.Environment["ENCLAVE_WIRELESS_DISPLAY"] = direct ? "1" : "0";
            process = Process.Start(start)!;
        }

        internal static async Task<Session> Connect(string profile, bool cable, string? bridge = null, string? mirror = null, bool missingApple = false)
        {
            var session = new Session(profile, cable, "wireless", bridge, mirror, missingApple);
            try
            {
                await session.Expect("READY wireless", forbidden: "APPLE_SUPPORT");
                await session.Expect("DEVICES 1 ", forbidden: "APPLE_SUPPORT");
                await session.Send("SELECT 1 0");
                await session.Expect("STREAM 100 200", forbidden: "FIXTURE_DRIVER");
                return session;
            }
            catch { await session.DisposeAsync(); throw; }
        }

        internal Task Send(string line) => process.StandardInput.WriteLineAsync(line);

        internal async Task<string> Expect(string prefix, string? forbidden = null)
        {
            using var timeout = new CancellationTokenSource(ReplyTimeout);
            var lines = new List<string>();
            try
            {
                while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
                {
                    lines.Add(line);
                    if (line.StartsWith(prefix, StringComparison.Ordinal)) return line;
                    if (line.StartsWith("ERROR ", StringComparison.Ordinal) ||
                        (forbidden is not null && line.StartsWith(forbidden, StringComparison.Ordinal)))
                        throw new InvalidOperationException($"Unexpected engine reply {line}, waiting for {prefix}");
                }
            }
            catch (OperationCanceledException) { }
            throw new InvalidOperationException($"Missing engine reply {prefix}: {string.Join(" | ", lines.TakeLast(12))}");
        }

        public async ValueTask DisposeAsync()
        {
            process.StandardInput.Close();
            await process.WaitForExitAsync().WaitAsync(ReplyTimeout);
            var result = process.ExitCode;
            process.Dispose();
            if (result != expectedExit) throw new InvalidOperationException($"Fixture engine exited with {result}");
        }
    }
}
