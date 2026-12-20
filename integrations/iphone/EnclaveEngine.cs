// GPL-3.0-only. Built against the pinned iPhoneMirror sources; no upstream UI is created.
using System.IO;
using System.Text;
using System.Threading.Channels;
using System.Runtime.InteropServices;
using System.Globalization;
using IPhoneMirror.App.Interop;
using IPhoneMirror.App.Services;

namespace IPhoneMirror.App;

internal static class EnclaveEngine
{
    static readonly object outputGate=new();
    static void Emit(string value) { lock(outputGate){Console.WriteLine(value); Console.Out.Flush();} }
    static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
    static void Error(string text) => Emit("ERROR " + Encode(text));
    static string TouchHelp(string? code, bool wireless) => code switch {
        "developer_mode_revealed" or "developer_mode_required" => "在 iPhone 的「设置 → 隐私与安全性」开启开发者模式。重启并确认后，再回来连接。",
        "apple_device_not_trusted" => "解锁 iPhone，在手机弹窗中点「信任」，然后重试。",
        "apple_device_locked" => "请先解锁 iPhone，再重试。",
        "apple_device_not_found" or "wireless_device_not_discoverable" when wireless => "请解锁 iPhone，确认手机和电脑在同一网络后重试。",
        "apple_device_not_found" => "请插好数据线，解锁 iPhone 后重试。",
        "apple_usbmux_unavailable" => "iPhone 连接服务暂未就绪。请检查连接组件，重新插线后重试。",
        "apple_device_connection_timeout" => "等待 iPhone 响应超时。请解锁手机，确认信任后重试。",
        "bridge_runtime_unavailable" or "bridge_runtime_invalid" => "iPhone 控制组件缺失或校验失败。请修复飞地安装。",
        "developer_image_download_failed" or "developer_image_download_timeout" or "developer_image_download_rate_limited"
            => "未能下载 iPhone 开发支持文件。请检查电脑网络后重试。",
        "developer_image_download_incompatible" or "developer_image_no_new_candidate" or "developer_image_bundle_invalid"
            => "没有适配当前 iOS 的开发支持文件。请更新飞地或导出诊断。",
        "developer_image_download_integrity_failed" or "developer_image_verification_failed" or "developer_image_tss_rejected"
            => "iPhone 开发支持文件验证失败。请检查网络和系统时间后重试。",
        "developer_image_cache_failed" => "无法保存开发支持文件。请检查电脑可用空间。",
        "developer_image_required" when wireless => "请接上数据线，完成一次 iPhone 触控准备。",
        "developer_image_required" or "developer_image_mount_failed" or "developer_image_mount_timeout"
            or "developer_image_prepare_timeout" or "developer_image_remount_failed" or "developer_image_service_unavailable"
            or "developer_image_service_timeout" or "developer_image_check_failed"
            => "iPhone 开发支持文件未就绪。请解锁手机并重新插线，再试一次。",
        "remote_control_unsupported_ios" => "当前 iOS 版本不支持这项精准触控。可以先使用投屏。",
        "remote_control_service_unavailable" or "remote_control_gate_unavailable" or "coredevice_proxy_unavailable"
            or "control_service_start_timeout" or "touch_surface_unavailable" or "gate_unavailable" or "gate_timeout"
            => "iPhone 触控服务未就绪。请保持解锁，重新插线后重试。",
        "bridge_exited" or "bridge_output_closed" => "电脑上的触控组件已退出，请重试或导出诊断。",
        "wireless_remote_pairing_required" or "wireless_pairing_required" => "首次开启无线触控，需要插线确认这台 iPhone。",
        "stale_selection" => "设备列表已更新，请返回重选。",
        "device_identity_mismatch" => "控制设备与所选 iPhone 不一致。请返回，确认手机后重试。",
        "preview_unavailable" => "暂时收不到画面。请先解锁 iPhone，或改用屏幕镜像。",
        "direct_timeout" => "没有找到这台 iPhone。请确认手机已解锁，并与电脑连接同一网络。",
        "target_save_failed" => "无法保存直连设备。请检查电脑上的可用空间和文件权限。",
        _ => wireless ? "无线触控未连上。请重新插线设置，或导出诊断。" : "触控未连上。请保持手机解锁，重试或导出诊断。"
    };
    static void TouchError(int request, string? code, bool wireless) {
        var action = code switch {
            "wireless_remote_pairing_required" or "wireless_pairing_required" or "developer_image_required" when wireless => "setup",
            "apple_usbmux_unavailable" when !wireless => "apple",
            _ => "retry"
        };
        string reason = code switch {
            "apple_device_not_trusted" => "trust",
            "apple_device_locked" => "locked",
            "apple_usbmux_unavailable" => "driver",
            "device_identity_mismatch" or "stale_selection" => "identity",
            "apple_device_connection_timeout" or "direct_timeout" => "timeout",
            "remote_control_service_unavailable" or "coredevice_proxy_unavailable" or "control_service_start_timeout"
                or "remote_control_gate_unavailable" or "touch_surface_unavailable" => "service",
            _ when code?.StartsWith("developer_image_",StringComparison.Ordinal)==true => "image",
            _ when code?.StartsWith("developer_mode_",StringComparison.Ordinal)==true => "developer",
            _ when code?.StartsWith("bridge_",StringComparison.Ordinal)==true => "bridge",
            _ when code?.StartsWith("wireless_",StringComparison.Ordinal)==true => "network",
            _ => "unknown"
        };
        Emit($"TOUCH_REASON {(wireless?"wireless":"usb")} {reason}");
        Emit($"TOUCH_ERROR {request} {Encode(TouchHelp(code, wireless))} {action}");
    }
    static string CaptureHelp(string message, bool wireless) =>
        !wireless && message.Contains("Apple USB device not found", StringComparison.OrdinalIgnoreCase)
            ? "iPhone 的有线画面接口暂未就绪。请重新插线再试，仍有问题可导出诊断。"
            : message;

    static string DriverHelp(WiredDriverStatus status) => status switch
    {
        WiredDriverStatus.Replug => "有线画面组件已准备好。请重新插入数据线，再连接这台 iPhone。",
        WiredDriverStatus.Restart => "请重启电脑，再连接这台 iPhone。",
        WiredDriverStatus.Cancelled => "已取消 Windows 授权。允许后可重试有线连接。",
        WiredDriverStatus.Disconnected => "找不到刚选的 iPhone。请接上数据线并解锁，再重试。",
        WiredDriverStatus.Busy => "Windows 正在完成上一次驱动准备。稍后可重试。",
        WiredDriverStatus.ComponentUnavailable => "有线画面组件缺失或损坏。请重新运行飞地安装包修复。",
        _ => "Windows 未能准备这台 iPhone 的有线画面。请重新插线后重试，或导出诊断。"
    };

    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--verify-wired-driver-payload"]) return EnclaveUsbCaptureSetup.VerifyBundle();
        if (args is ["--check-wired-driver"] or ["--prepare-wired-driver"])
            return EnclaveUsbCaptureSetup.RunInstallerAsync(args[0] == "--check-wired-driver").GetAwaiter().GetResult();
        if (args.Length != 4 || args[0] != "--enclave-host" ||
            args[1] is not ("usb" or "wireless") ||
            !long.TryParse(args[3], out var hwnd) || hwnd == 0 ||
            !Console.IsInputRedirected || !Console.IsOutputRedirected) return 2;
        SetProcessDPIAware();
        try { using var surface=new EngineSurface((nint)hwnd);return RunAsync(args[1] == "wireless",surface.Handle).GetAwaiter().GetResult(); }
        catch { Error("iPhone 引擎启动失败，请导出诊断后重试。"); return 1; }
    }

    // D3D/DirectComposition targets stay owned by the renderer process. This is
    // a disabled child surface, not the upstream application's window or UI.
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    sealed class EngineSurface : IDisposable {
        [StructLayout(LayoutKind.Sequential)] struct Message { public nint Hwnd;public uint Id;public nuint W;public nint L;public uint Time;public int X,Y;public uint Private; }
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int Left,Top,Right,Bottom; }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint CreateWindowEx(int ex,string cls,string title,int style,int x,int y,int w,int h,nint parent,nint menu,nint instance,nint param);
        [DllImport("user32.dll")] static extern bool GetClientRect(nint hwnd,out Rect rect);
        [DllImport("user32.dll")] static extern bool DestroyWindow(nint hwnd);
        [DllImport("user32.dll")] static extern int GetMessage(out Message message,nint hwnd,uint min,uint max);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref Message message);
        [DllImport("user32.dll")] static extern nint DispatchMessage(ref Message message);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread,uint message,nuint w,nint l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] internal static extern bool MoveWindow(nint hwnd,int x,int y,int width,int height,bool repaint);
        readonly Thread thread;uint threadId;
        public nint Handle {get;}
        public EngineSurface(nint parent) {
            var ready=new TaskCompletionSource<nint>(TaskCreationOptions.RunContinuationsAsynchronously);
            thread=new Thread(()=>{
                threadId=GetCurrentThreadId();GetClientRect(parent,out var bounds);
                var child=CreateWindowEx(0,"STATIC","",unchecked((int)0x58000000),0,0,Math.Max(1,bounds.Right),Math.Max(1,bounds.Bottom),parent,0,0,0);
                ready.SetResult(child);
                if(child==0)return;
                try{while(GetMessage(out var message,0,0,0)>0){TranslateMessage(ref message);DispatchMessage(ref message);}}
                finally{DestroyWindow(child);}
            }) {IsBackground=true,Name="Enclave iOS renderer surface"};
            thread.Start();Handle=ready.Task.GetAwaiter().GetResult();
            if(Handle==0)throw new InvalidOperationException("Could not create renderer surface");
        }
        public void Dispose(){PostThreadMessage(threadId,0x12,0,0);thread.Join(2000);}
    }

    static async Task<int> RunAsync(bool wireless, nint view, EnclaveUsbCaptureSetup? captureSetup = null)
    {
        var profileDirectory = EnclaveLaunch.ProfileDirectory;
        Environment.SetEnvironmentVariable("IPHONE_MIRROR_APP_LOG_DIRECTORY",Path.Combine(profileDirectory,"Logs"));
        DiagnosticLogger.Initialize();
        var commands = Channel.CreateBounded<string>(new BoundedChannelOptions(256) { SingleReader = true, SingleWriter = true });
        using var stop = new CancellationTokenSource();
        int pendingActions = 0;
        static bool IsLayout(string message) => message.StartsWith("SIZE ",StringComparison.Ordinal);
        // EOF is cancellation, not a command queued behind device work.
        _ = Task.Run(async () => {
            try { while (await Console.In.ReadLineAsync() is { } line) {
                if (line.Length > 4096) break;
                if (!IsLayout(line)) Interlocked.Increment(ref pendingActions);
                await commands.Writer.WriteAsync(line, stop.Token);
            } } catch { }
            finally { stop.Cancel(); commands.Writer.TryComplete(); }
        });
        using var core = new NativeCore();
        captureSetup ??= new EnclaveUsbCaptureSetup();
        await using var hid = new BluetoothHidMouseService();
        await using var touch = new UsbTouchBridgeHost();
        Task? touchStart=null;
        CancellationTokenSource? touchCancel=null;
        bool touchMode=false,touchDown=false;
        double touchX=0,touchY=0;
        long touchSequence=0;
        NativeDeviceInfo[] controlDevices=[];
        var bindings = new EnclavePhoneBindings(profileDirectory);
        (string Mirror,string Phone)? confirmedThisSession = null;
        // The stock upstream bridge speaks USB/Wi-Fi touch, but does not
        // implement Enclave's optional setup or direct preview extensions.
#if ENCLAVE_UPSTREAM_BRIDGE
        bool extendedBridge = false;
#else
        bool extendedBridge = true;
#endif
        bool directEntry = extendedBridge && wireless && Environment.GetEnvironmentVariable("ENCLAVE_WIRELESS_DISPLAY") == "1";
        bool receiverRunning = false;
        bool oneTapRequested = false, announced = false;
        bool wakeRequested = false, awaitingUnlock = false, manualKeyDown = false;
        long lockStart = 0;
        EnclaveOneTap? assistant = null;
        string receiverName = "Enclave iOS";
        long directStart = 0, firstInteractive = 0;
        Environment.SetEnvironmentVariable("ENCLAVE_ONE_TAP", null);
        bool directRequest = false;
        string? directId = null;
        CancellationTokenSource? previewStop = null;
        DateTime mirrorDeadline = DateTime.MinValue;
        DateTime pendingUntil = DateTime.MinValue;
        bool prompted = false;
        EnclaveDirectDisplay? display = null;
        Environment.SetEnvironmentVariable("ENCLAVE_DISPLAY_PIPE", null);
        int controlRequest=0, lastControlRequest=0, verifiedTouchRequest=0;
        EventHandler<BridgeStatusEventArgs>? touchStatus = null;
        NativeSessionHandle? handle = null;
        var devices = Array.Empty<NativeDeviceInfo>();
        IReadOnlyList<BluetoothClientInfo> clients = Array.Empty<BluetoothClientInfo>();
        string deviceId = "", deviceName = "", deviceSnapshot = "", clientSnapshot = "";
        bool bluetoothStarted = false;
        string boundClient="";
        int deviceRevision=0,clientRevision=0;
        int oldState = -1, oldWidth = 0, oldHeight = 0;
        DateTime nextPoll = DateTime.MinValue;
        var bridgePath = Path.Combine(AppContext.BaseDirectory, "tools", "iUsbBridge.exe");
        bool HasControl() => touchMode && touch.IsReady && controlRequest != 0 &&
            Volatile.Read(ref verifiedTouchRequest) == controlRequest;
        bool TouchReady() => HasControl() && (!directRequest ||
            display is {Fresh:true} current && (!current.WaitingForUnlock || current.ConfirmedLocked));
        void EndAssistance(string reason) {
            if (assistant == null) return;
            assistant.Stop(reason);
            assistant = null;
            if (display != null) display.Assistant = null;
            Emit($"AUTO_STAGE {reason}");
        }
        void EndUpgrade() {
            if (!directEntry) return;
            EndAssistance("cancelled");
            announced = false;
            receiverName = "Enclave iOS";
            if (handle != null) {
                NativeCore.DetachDevicePreview(handle,view);
                try { core.StopDeviceSession(handle); } catch { }
                core.DestroyDeviceSession(handle);
                handle = null;
            }
            if (receiverRunning) core.StopWirelessReceiver();
            receiverRunning = prompted = false;
            devices = []; deviceSnapshot = "";
            mirrorDeadline = DateTime.MinValue;
        }
        async Task StopTouchAsync() {
            var previousRequest = controlRequest;
            oneTapRequested = false;
            wakeRequested = awaitingUnlock = manualKeyDown = false;
            lockStart = 0;
            Volatile.Write(ref verifiedTouchRequest, 0);
            controlRequest = 0;
            controlDevices = [];
            touchCancel?.Cancel();
            if (touchStatus is not null) touch.StatusChanged -= touchStatus;
            touchStatus = null;
            if(touchStart!=null)try{await touchStart;}catch(OperationCanceledException){}
            EndUpgrade();
            previewStop?.Dispose(); previewStop = null;
            display?.Dispose(); display = null;
            directRequest = false; directId = null;
            await touch.StopAsync();
            touchCancel?.Dispose();touchCancel=null;touchStart=null;touchMode=false;touchDown=false;
            if (previousRequest > 0 && !stop.IsCancellationRequested) Emit($"TOUCH_CONTROL {previousRequest} 0");
        }

        async Task StopBluetoothAsync() {
            if (!bluetoothStarted) return;
            await hid.ReleaseAllAsync();
            await hid.StopAsync();
            bluetoothStarted = false;
            boundClient = "";
            clients = [];
            Emit("CONTROL 0");
        }

        bool NeedsAppleSupport() {
            var environment = core.GetEnvironment();
            return environment.StandardMuxAvailable == 0 && environment.CaptureMuxAvailable == 0;
        }

        void ObserveTouch(int request, bool useWireless, CancellationToken token) {
            touchStatus = (sender, status) => {
                if (token.IsCancellationRequested || Volatile.Read(ref verifiedTouchRequest) != request) return;
                if (status.EventName == "error" || status is { EventName: "status", Code: "terminated" }) {
                    lock (outputGate) {
                        if (Interlocked.CompareExchange(ref verifiedTouchRequest, 0, request) == request)
                            TouchError(request, status.Code, useWireless);
                    }
                }
            };
            touch.StatusChanged += touchStatus;
        }

        void StartTouch(string udid, bool useWireless, int request, string? confirmedMirror = null) {
            touchMode = true;
            touchDown = false;
            touchCancel = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            var token = touchCancel.Token;
            ObserveTouch(request, useWireless, token);
            touchStart = Task.Run(async () => {
                try {
                    if (extendedBridge && confirmedMirror is not null) {
                        var failure = await EnclaveUsbSetup.RunAsync(bridgePath, udid, wireless: true, token);
                        token.ThrowIfCancellationRequested();
                        if (failure is not null) { TouchError(request, failure, false); return; }
                    }
                    await touch.StartAsync(useWireless ? UsbTouchTransport.Wireless : UsbTouchTransport.Usb,
                        udid, bridgePath, token);
                    token.ThrowIfCancellationRequested();
                    if (!touch.IsReady) { TouchError(request, touch.LastErrorCode, useWireless); return; }
                    if (confirmedMirror is not null) {
                        confirmedThisSession=(confirmedMirror,udid);
                        try { bindings.Remember(confirmedMirror, udid); }
                        catch (IOException) { DiagnosticLogger.ReverseControlWarning("usb", "enclave_binding_save_failed"); }
                        catch (UnauthorizedAccessException) { DiagnosticLogger.ReverseControlWarning("usb", "enclave_binding_save_failed"); }
                    }
                    lock (outputGate) {
                        token.ThrowIfCancellationRequested();
                        if (touch.IsReady) {
                            Volatile.Write(ref verifiedTouchRequest, request);
                            Emit($"TOUCH_CONTROL {request} 1");
                        } else TouchError(request, touch.LastErrorCode, useWireless);
                    }
                } catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (BridgeUserActionRequiredException error) {
                    if (!token.IsCancellationRequested) TouchError(request, error.Code, useWireless);
                } catch {
                    if (!token.IsCancellationRequested) TouchError(request, touch.LastErrorCode, useWireless);
                }
            }, token);
        }
        void StartDirect(string udid, bool prepare, int request) {
            directRequest = true;
            directStart = Environment.TickCount64;
            var guide = assistant = oneTapRequested ? new EnclaveOneTap() : null;
            nextPoll = DateTime.MinValue;
            directId = udid;
            touchMode = true;
            touchDown = false;
            touchCancel = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            var token = touchCancel.Token;
            var frames = previewStop = CancellationTokenSource.CreateLinkedTokenSource(token);
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            ObserveTouch(request, true, token);
            touchStart = Task.Run(async () => {
                string? failure = null;
                bool wirelessStep = !prepare;
                bool receiving = false;
                try {
                    if (prepare) {
                        var setupFailure = await EnclaveUsbSetup.RunAsync(bridgePath, udid, wireless: true, token);
                        token.ThrowIfCancellationRequested();
                        if (setupFailure != null) { failure = setupFailure; return; }
                        await touch.StartAsync(UsbTouchTransport.Usb, udid, bridgePath, token);
                        token.ThrowIfCancellationRequested();
                        if (!touch.IsReady) { failure = touch.LastErrorCode ?? "startup_failed"; return; }
                        await touch.StopAsync();
                        token.ThrowIfCancellationRequested();
                        try { bindings.SaveDirectTarget(udid); }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                            failure = "target_save_failed"; return;
                        }
                        wirelessStep = true;
                        Emit($"DIRECT_PREPARED {request}");
                    }
                    var channel = new EnclaveDirectDisplay(view) { Assistant = guide };
                    Volatile.Write(ref display, channel);
                    // One engine owns one bridge at a time. Only the wireless
                    // child inherits this ephemeral, current-user pipe name.
                    Environment.SetEnvironmentVariable("ENCLAVE_DISPLAY_PIPE", channel.Name);
                    if (guide != null) Environment.SetEnvironmentVariable("ENCLAVE_ONE_TAP", "1");
                    try {
                        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                        deadline.CancelAfter(TimeSpan.FromSeconds(32));
                        await touch.StartAsync(UsbTouchTransport.Wireless, udid, bridgePath, deadline.Token);
                    } finally {
                        Environment.SetEnvironmentVariable("ENCLAVE_DISPLAY_PIPE", null);
                        Environment.SetEnvironmentVariable("ENCLAVE_ONE_TAP", null);
                    }
                    token.ThrowIfCancellationRequested();
                    if (!touch.IsReady) { failure = touch.LastErrorCode ?? "startup_failed"; return; }
                    receiving = true;
                    await channel.ReceiveAsync((width, height) => {
                        lock (outputGate) {
                            token.ThrowIfCancellationRequested();
                            if (!touch.IsReady) throw new IOException();
                            if (Volatile.Read(ref verifiedTouchRequest) != request)
                                Emit($"DIRECT_FIRST_MS {elapsed.ElapsedMilliseconds}");
                            Volatile.Write(ref verifiedTouchRequest, request);
                            Emit($"DIRECT_STREAM {request} {width} {height}");
                        }
                    },(count,ms)=>Emit($"DIRECT_SAMPLE {count} {ms}"),frames.Token);
                } catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (BridgeUserActionRequiredException error) { failure = error.Code; }
                catch (OperationCanceledException) { failure = receiving ? "preview_unavailable" : "direct_timeout"; }
                catch { failure = receiving ? "preview_unavailable" : touch.LastErrorCode ?? "startup_failed"; }
                finally {
                    // A confirmed AirPlay upgrade takes over only the picture.
                    // Its original wireless HID connection stays bound.
                    if (!frames.IsCancellationRequested || token.IsCancellationRequested)
                        Interlocked.CompareExchange(ref verifiedTouchRequest, 0, request);
                    display?.Dispose();
                    if (!frames.IsCancellationRequested && failure != null)
                        TouchError(request, failure, wirelessStep);
                }
            }, token);
        }

        bool OpenReceiver(bool optional = false) {
            void ReceiverFailure(string message) {
                if (optional) Emit($"MIRROR_NOTICE {controlRequest} unavailable");
                else Error(message);
            }
            if (receiverRunning) return true;
            var receiverDirectory = Path.Combine(AppContext.BaseDirectory, "Wireless");
            if (!RuntimeBinaryIntegrity.VerifyWirelessDirectory(receiverDirectory, out _)) {
                ReceiverFailure("无线投屏组件缺失或损坏，请修复飞地安装。");
                return false;
            }
            var result = core.StartWirelessReceiver(receiverName, Path.Combine(receiverDirectory,"Enclave.iOS.AirPlay.exe"), 1920, 1080, 60);
            if (!result.Success) { ReceiverFailure(result.Message); return false; }
            receiverRunning = true;
            oldState = -1; nextPoll = DateTime.MinValue;
            return true;
        }

        void CancelUpgrade(string reason) {
            EndUpgrade();
            Emit($"MIRROR_NOTICE {controlRequest} {reason}");
        }
        // Called only on the command reader, never by a frame callback. A user
        // command, EOF or lock change wins over any not-yet-sent action.
        async Task AssistAsync() {
            if (assistant is not { } guide || touchDown || !TouchReady() || prompted || handle != null) return;
            if (Environment.TickCount64-directStart>(lockStart==0 ? 45000 : 105000)) { EndAssistance("interrupted"); return; }
            var proposed = guide.Next();
            if (guide.Done) {
                var reason=guide.Reason;
                EndAssistance(reason);
                Emit($"MIRROR_NOTICE {controlRequest} manual {Encode(receiverName)}");
                return;
            }
            if (proposed is not EnclaveOneTap.Gesture gesture) return;
            // Resizing the Windows child after first frame doesn't change
            // normalized device coordinates. A rotated phone invalidates Valid.
            bool CanSend() => !stop.IsCancellationRequested && Volatile.Read(ref pendingActions)==0 &&
                TouchReady() && guide.Valid && assistant==guide;
            if (!CanSend()) { EndAssistance("interrupted"); return; }
            touchX=gesture.From.X; touchY=gesture.From.Y;
            async Task PointAsync(string phase) {
                await touch.SendTouchBatchAsync([new TouchPoint(1,phase,touchX,touchY)],
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()*1000000, ++touchSequence, stop.Token);
            }
            bool swipe=gesture.Step=="swipe";
            try {
                touchDown=true;
                await PointAsync("down");
                for (int step=1; step <= (swipe ? 11 : 1); step++) {
                    await Task.Delay(swipe ? 15 : 36,stop.Token);
                    if (!CanSend()) { EndAssistance("interrupted"); return; }
                    if(swipe) {
                        touchY=gesture.From.Y+(gesture.To.Y-gesture.From.Y)*step/11;
                        await PointAsync("move");
                    }
                }
            } finally {
                touchDown=false;
                if(HasControl() && !stop.IsCancellationRequested) await PointAsync("up");
            }
            guide.Sent();
            if(gesture.Step=="receiver") EndAssistance("receiver");
            else Emit($"AUTO_STAGE {gesture.Step}");
        }
        // A previously authorized phone may report its lock state before it
        // permits any image. Only allow one non-toggle Home press in that gap.
        // Ordinary touch and keyboard input still require a visible live frame.
        async Task<bool> WaitForUnlock() {
            if (assistant==null || display is not { } screen) return false;
            if (screen.WaitingForUnlock) {
                if (!awaitingUnlock) {
                    if (announced) { EndAssistance("interrupted"); return true; }
                    awaitingUnlock=true;
                    lockStart=Environment.TickCount64;
                    Emit($"DIRECT_LOCKED {controlRequest}");
                    bool wake=wakeRequested;
                    wakeRequested=false;
                    if (wake && screen.ConfirmedLocked && directId!=null && directRequest &&
                        touch.IsReady && Volatile.Read(ref pendingActions)==0 && !stop.IsCancellationRequested) {
                        try {
                            try { await touch.SendButtonAsync(12,0x40,"down",stop.Token); }
                            finally { if(touch.IsReady)await touch.SendButtonAsync(12,0x40,"up",stop.Token); }
                            Emit("AUTO_STAGE wake_requested");
                        } catch (Exception) when (!stop.IsCancellationRequested) {
                            Emit("AUTO_STAGE wake_unavailable");
                        }
                    }
                }
                if (!screen.ConfirmedLocked || Environment.TickCount64-lockStart>60000)
                    EndAssistance("interrupted");
                return true;
            }
            if (awaitingUnlock) {
                if (Environment.TickCount64-lockStart>60000) { EndAssistance("interrupted"); return true; }
                if (!TouchReady() || touchDown || manualKeyDown) return true;
                awaitingUnlock=false;
                Emit("AUTO_STAGE unlocked");
            }
            return false;
        }
        async Task PollOneTap() {
            if (await WaitForUnlock()) return;
            if (assistant is not null && !receiverRunning && Volatile.Read(ref display)!=null) {
                receiverName=assistant.Name;
                if (!OpenReceiver(optional:true)) {
                    EndAssistance("unavailable"); receiverName="Enclave iOS"; return;
                }
                mirrorDeadline=DateTime.UtcNow.AddSeconds(90);
            }
            if (!receiverRunning) return;
            if (!announced && TouchReady()) {
                announced=true;
                firstInteractive=Environment.TickCount64;
                Emit($"MIRROR_NOTICE {controlRequest} automatic {Encode(receiverName)}");
            }
            await PollUpgrade();
            if (assistant!=null && announced) {
                if(Environment.TickCount64-firstInteractive>7000) {
                    EndAssistance("unavailable");
                    Emit($"MIRROR_NOTICE {controlRequest} manual {Encode(receiverName)}");
                } else if(core.GetWirelessReceiverStatus().Ready) await AssistAsync();
            }
        }
        void AttachMirror(int revision, int index, bool confirmed) {
            if (handle != null || !receiverRunning || directId == null || !TouchReady() ||
                revision != deviceRevision || index < 0 || index >= devices.Length) {
                CancelUpgrade("changed"); return;
            }
            var selected = devices[index];
            string? known = bindings.Resolve(selected.Udid,true);
            if (known == null ? !confirmed : !EnclavePhoneBindings.SameAppleDevice(known,directId)) {
                CancelUpgrade("different"); return;
            }
            if (!core.GetWirelessDevices().Any(d => d.Udid == selected.Udid)) {
                CancelUpgrade("changed"); return;
            }
            var result = core.CreateWirelessSession(selected.Udid,0,0,0,true,1);
            if (!result.Success || result.Handle == null) { CancelUpgrade("unavailable"); return; }
            handle = result.Handle;
            deviceId = selected.Udid; deviceName = selected.Name;
            pendingUntil = DateTime.UtcNow.AddSeconds(10);
        }
        async Task PollUpgrade() {
            if (DateTime.UtcNow >= mirrorDeadline) { CancelUpgrade("timeout"); return; }
            if (!TouchReady() || directId == null) return;
            if (handle == null) {
                var found = core.GetWirelessDevices().ToArray();
                var snapshot = string.Join("\n",found.Select(d=>d.Udid+"|"+d.Name));
                if (snapshot == deviceSnapshot) return;
                devices = found; deviceSnapshot = snapshot; deviceRevision++;
                if (devices.Length == 0) {
                    if (prompted) CancelUpgrade("changed");
                    return;
                }
                EndAssistance("incoming");
                var known = bindings.Resolve(devices[0].Udid,true);
                if (devices.Length == 1 && known != null && !prompted)
                    AttachMirror(deviceRevision,0,false);
                else {
                    prompted = true;
                    Emit($"MIRROR_OPTIONS {controlRequest} {deviceRevision} " +
                        string.Join(" ",devices.Select(d=>Encode(string.IsNullOrWhiteSpace(d.Name)?"iPhone":d.Name))));
                }
                return;
            }
            var state = core.GetDeviceSessionStatus(handle);
            if (DateTime.UtcNow >= pendingUntil || state.State is CaptureState.Error or CaptureState.Stopped) {
                CancelUpgrade("unavailable"); return;
            }
            if (state.State != CaptureState.Streaming || state.Width <= 0 || state.Height <= 0) return;
            if (state.Width > 16384 || state.Height > 16384) { CancelUpgrade("unavailable"); return; }
            if (!NativeCore.AttachDevicePreview(handle,view)) { CancelUpgrade("unavailable"); return; }
            previewStop!.Cancel();
            await touchStart!;
            stop.Token.ThrowIfCancellationRequested();
            if (!HasControl()) { CancelUpgrade("unavailable"); return; }
            if (prompted) {
                try { bindings.Remember(deviceId,directId); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                    DiagnosticLogger.ReverseControlWarning("wireless","enclave_binding_save_failed");
                }
            }
            directRequest = directEntry = false;
            oldState = (int)state.State; oldWidth = (int)state.Width; oldHeight = (int)state.Height;
            Emit($"MIRROR_STREAM {controlRequest} {oldWidth} {oldHeight}");
            Emit($"MIRROR_READY_MS {Environment.TickCount64-directStart}");
        }
        try {
            if (wireless && !directEntry && !OpenReceiver()) return 1;
            Emit("READY " + (wireless ? "wireless" : "usb"));
            if (directEntry) Emit("DIRECT_OFFER " + (bindings.DirectTarget() == null ? "setup" : "saved"));
            if (!wireless && NeedsAppleSupport()) Emit("APPLE_SUPPORT");
            while (!stop.IsCancellationRequested) {
                while (commands.Reader.TryRead(out var line) && !stop.IsCancellationRequested) {
                    if (!IsLayout(line)) Interlocked.Decrement(ref pendingActions);
                    var parts = line.Split(' ');
                    try {
                        if (assistant!=null && parts[0] is "TOUCH" or "BACK" or "HOME" or "RECENT" or "KEY" or "RELEASE") {
                            bool onLockScreen=display?.ConfirmedLocked==true && TouchReady();
                            bool completing=manualKeyDown && line=="KEY 0 0" ||
                                touchDown && parts[0]=="TOUCH" && parts.Length>1 && parts[1]=="up";
                            if ((onLockScreen || completing) && parts[0] is "KEY" or "TOUCH") {
                                wakeRequested=false;
                                if (parts[0]=="KEY") manualKeyDown=line!="KEY 0 0";
                            } else if (HasControl() || parts[0]=="RELEASE") EndAssistance("interrupted");
                        }
                        if(parts[0]=="SIZE"&&parts.Length==3&&int.TryParse(parts[1],out int w)&&int.TryParse(parts[2],out int h)&&w>0&&h>0&&w<=16384&&h<=16384) EngineSurface.MoveWindow(view,0,0,w,h,false);
                        else if (directEntry && handle == null && (parts.Length==2 || parts.Length==3 && parts[2]=="AUTO" ||
                            parts is ["DIRECT_START", _, "AUTO", "WAKE"]) &&
                            parts[0] is "DIRECT_START" or "DIRECT_SETUP" &&
                            int.TryParse(parts[1],out int attempt) && attempt > lastControlRequest) {
                            await StopTouchAsync();
                            lastControlRequest = controlRequest = attempt;
                            oneTapRequested = parts.Length>=3;
                            wakeRequested = parts.Length==4;
                            directRequest = true;
                            if (parts[0] == "DIRECT_START") {
                                var target = bindings.DirectTarget();
                                if (target is null) TouchError(attempt, "wireless_pairing_required", true);
                                else StartDirect(target, false, attempt);
                            } else {
                                try {
                                    controlDevices = core.GetDevices(true).Where(d => d.UsbConnected != 0 &&
                                        EnclavePhoneBindings.IsAppleUdid(d.Udid)).ToArray();
                                    if (controlDevices.Length == 0 && NeedsAppleSupport()) Emit($"APPLE_SUPPORT {attempt}");
                                    else Emit($"TOUCH_DEVICES {attempt} " + string.Join(" ",controlDevices.Select(d=>Encode(d.Name+" · "+d.ProductType))));
                                } catch { TouchError(attempt, "apple_device_not_found", false); }
                            }
                        }
                        else if (directEntry && parts.Length>=2 && int.TryParse(parts[1],out var upgrade) &&
                            upgrade>0 && upgrade==controlRequest && parts[0].StartsWith("MIRROR_",StringComparison.Ordinal)) {
                            if (parts[0]=="MIRROR_LISTEN" && TouchReady() && !receiverRunning && OpenReceiver(optional:true)) {
                                mirrorDeadline = DateTime.UtcNow.AddSeconds(90);
                                announced = true;
                                Emit($"MIRROR_NOTICE {controlRequest} listening");
                            } else if (parts[0]=="MIRROR_SELECT" && prompted && parts.Length==4 &&
                                int.TryParse(parts[2],out int mr) && int.TryParse(parts[3],out int mi))
                                AttachMirror(mr,mi,true);
                            else if (parts[0]=="MIRROR_CANCEL") CancelUpgrade("cancelled");
                        }
                        else if (directEntry && line == "DIRECT_FORGET") {
                            await StopTouchAsync();
                            try { bindings.SaveDirectTarget(null); Emit("DIRECT_OFFER setup"); }
                            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error(TouchHelp("target_save_failed",true)); }
                        }
                        else if (directEntry && handle == null && line == "AIRPLAY") {
                            await StopTouchAsync();
                            // Return to the connection card on a failed listener.
                            // REFRESH_DEVICES cannot revive a receiver that never started.
                            if (!OpenReceiver()) return 1;
                            directEntry = false;
                            Emit("AIRPLAY_ACTIVE");
                        }
                        else if (handle is null && line == "REFRESH_DEVICES") {
                            oldState = -1;
                            nextPoll = DateTime.MinValue;
                            if (!wireless && NeedsAppleSupport()) Emit("APPLE_SUPPORT");
                        }
                        else if (parts[0] == "SELECT" && !directEntry && handle == null && parts.Length == 3 && int.TryParse(parts[1],out int revision) && int.TryParse(parts[2],out int index)) {
                            if (revision!=deviceRevision || index<0 || index>=devices.Length) {
                                if (!wireless) {
                                    Error("设备列表已更新，请重新选择 iPhone。");
                                    oldState=-1;nextPoll=DateTime.MinValue;
                                }
                                continue;
                            }
                            var device = devices[index];
                            Emit("CONNECTING");
                            if (!wireless && device.PairRecordPresent == 0 && EnclavePhoneBindings.IsAppleUdid(device.Udid)) {
                                if (!extendedBridge) {
                                    Error("请先在「Apple 设备」中连接并在 iPhone 确认信任，然后重新选择。");
                                    continue;
                                }
                                Emit("USB_TRUST");
                                var failure = await EnclaveUsbSetup.RunAsync(bridgePath, device.Udid, wireless: false, stop.Token);
                                if (failure is not null) { Error(TouchHelp(failure, false)); continue; }
                            }
                            if (!wireless) {
                                var status = await captureSetup.PrepareAsync(device.Udid, inspectOnly: false,
                                    () => Emit("USB_CAPTURE_PREPARING"), stop.Token);
                                Emit("USB_CAPTURE_STATUS " + status);
                                if (status == WiredDriverStatus.AppleRequired) { Emit("APPLE_SUPPORT"); continue; }
                                if (status != WiredDriverStatus.Ready) { Error(DriverHelp(status)); continue; }
                            }
                            stop.Token.ThrowIfCancellationRequested();
                            var result = wireless ? core.CreateWirelessSession(device.Udid,0,0,0,true,1) : core.CreateDeviceSession(device.Udid,0,0,0,true,1);
                            if (!result.Success || result.Handle==null) { Error(CaptureHelp(result.Message, wireless)); continue; }
                            handle = result.Handle; deviceId = device.Udid; deviceName = device.Name;
                            if (!NativeCore.AttachDevicePreview(handle,view)) { Error("无法将手机画面绘制到飞地，请返回后重试。"); return 1; }
                        }
                        else if (parts[0] == "BLUETOOTH" && handle != null && !directEntry) {
                            await StopTouchAsync();
                            clientSnapshot="force-refresh";boundClient="";
                            bluetoothStarted = await hid.StartAsync(deviceId,deviceName,cancellationToken:stop.Token);
                            if (!bluetoothStarted) Error("蓝牙控制未能启动，请检查电脑蓝牙是否开启并支持 BLE 外设模式。");
                        }
                        else if (line == "BLUETOOTH_STOP") await StopBluetoothAsync();
                        else if(parts[0]=="TOUCH_LIST"&&!directEntry&&parts.Length==3&&parts[1] is "usb" or "wireless" or "tethered"&&handle!=null&&
                                int.TryParse(parts[2],out int request)&&request>lastControlRequest) {
                            await StopTouchAsync();
                            await StopBluetoothAsync();
                            lastControlRequest=controlRequest=request;
                            var useWireless = parts[1] == "wireless";
                            if (useWireless || !wireless || parts[1] == "tethered") {
                                var udid = wireless && confirmedThisSession is { } pair && pair.Mirror==deviceId
                                    ? pair.Phone : bindings.Resolve(deviceId, wireless);
                                if (udid is not null) StartTouch(udid, useWireless, request);
                                else TouchError(request, useWireless ? "wireless_pairing_required" : "apple_device_not_found", useWireless);
                                continue;
                            }
                            try {
                                controlDevices=core.GetDevices(true).Where(d=>d.UsbConnected!=0&&EnclavePhoneBindings.IsAppleUdid(d.Udid)).ToArray();
                                if (controlDevices.Length == 0 && NeedsAppleSupport()) Emit($"APPLE_SUPPORT {request}");
                                else Emit($"TOUCH_DEVICES {request} " + string.Join(" ",controlDevices.Select(d=>Encode(d.Name+" · "+d.ProductType))));
                            } catch { TouchError(request, "apple_device_not_found", false); }
                        }
                        else if(parts[0]=="TOUCH_BIND"&&parts.Length==3&&int.TryParse(parts[1],out int cr)&&cr>0&&cr==controlRequest&&touchStart==null) {
                            if(!int.TryParse(parts[2],out int ci)||ci<0||ci>=controlDevices.Length) {
                                TouchError(cr, "stale_selection", false);
                                continue;
                            }
                            if (!extendedBridge && controlDevices[ci].PairRecordPresent == 0) {
                                controlDevices = [];
                                TouchError(cr, "apple_device_not_trusted", false);
                                continue;
                            }
                            var selected = controlDevices[ci].Udid;
                            controlDevices = [];
                            if (directRequest) StartDirect(selected, true, cr);
                            else StartTouch(selected, false, cr, confirmedMirror: wireless ? deviceId : null);
                        }
                        else if(parts[0]=="TOUCH_CANCEL"&&parts.Length==2&&int.TryParse(parts[1],out int cancel)&&cancel==controlRequest)await StopTouchAsync();
                        else if(parts[0]=="TOUCH"&&parts.Length==4&&(TouchReady()||parts[1]=="up"&&HasControl())&&parts[1] is "down" or "move" or "up"&&double.TryParse(parts[2],NumberStyles.Float,CultureInfo.InvariantCulture,out double tx)&&double.TryParse(parts[3],NumberStyles.Float,CultureInfo.InvariantCulture,out double ty)&&double.IsFinite(tx)&&double.IsFinite(ty)&&tx>=0&&tx<=1&&ty>=0&&ty<=1) {
                            if(parts[1]=="move"&&!touchDown)continue;
                            touchX=tx;touchY=ty;touchDown=parts[1]!="up";
                            await touch.SendTouchBatchAsync([new TouchPoint(1,parts[1],tx,ty)],DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()*1000000,++touchSequence,stop.Token);
                        }
                        else if (line == "BACK" && TouchReady() && !touchDown) {
                            // iOS apps that support edge-back accept the same gesture as a finger.
                            touchX = 0.007; touchY = 0.5; touchDown = true;
                            Task SendGesturePoint(string phase) => touch.SendTouchBatchAsync([new TouchPoint(1, phase, touchX, touchY)],
                                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000000, ++touchSequence, stop.Token);
                            try {
                                await SendGesturePoint("down");
                                for (int step = 1; step <= 10; step++) {
                                    await Task.Delay(19, stop.Token);
                                    if (!TouchReady()) break;
                                    touchX = 0.007 + 0.045 * step;
                                    await SendGesturePoint("move");
                                }
                            } finally {
                                touchDown = false;
                                if (HasControl() && !stop.IsCancellationRequested) await SendGesturePoint("up");
                            }
                        }
                        else if (parts[0] == "BIND" && parts.Length == 3 && int.TryParse(parts[1],out int revisionClient) && revisionClient==clientRevision && int.TryParse(parts[2],out int client) && client >= 0 && client < clients.Count) {
                            if (!await hid.BindTargetClientAsync(clients[client].Id)) Error("蓝牙设备绑定失败，请重新配对。");
                            else boundClient=clients[client].Id;
                        }
                        else if(parts[0] is "SELECT" or "BIND") Error("设备列表已更新，请重新选择。");
                        else if (parts[0] == "RELEASE") {
                            if(HasControl()){
                                if(touchDown)await touch.SendTouchBatchAsync([new TouchPoint(1,"up",touchX,touchY)],DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()*1000000,++touchSequence,stop.Token);
                                touchDown=false;await touch.SendKeyboardAsync([],stop.Token);
                            }else await hid.ReleaseAllAsync();
                        }
                        else if(parts[0]=="KEY"&&(TouchReady()||line=="KEY 0 0"&&HasControl())&&parts.Length==3&&byte.TryParse(parts[1],out byte mods)&&byte.TryParse(parts[2],out byte key)) {
                            var keys=new List<byte>();if(key!=0)keys.Add(key);for(int bit=0;bit<8;bit++)if((mods&(1<<bit))!=0)keys.Add((byte)(224+bit));
                            await touch.SendKeyboardAsync(keys,stop.Token);
                        }
                        else if(parts[0] is "HOME" or "RECENT"&&TouchReady()) {
                            int count=parts[0]=="RECENT"?2:1;
                            for(int n=0;n<count;n++){await touch.SendButtonAsync(12,0x40,"down",stop.Token);await touch.SendButtonAsync(12,0x40,"up",stop.Token);if(n+1<count)await Task.Delay(100,stop.Token);}
                        }
                        else if (parts[0] == "MOUSE" && hid.IsConnected && boundClient.Length>0 && hid.TargetClientId==boundClient && parts.Length == 5 &&
                            int.TryParse(parts[1],out int dx) && int.TryParse(parts[2],out int dy) && byte.TryParse(parts[3],out byte buttons) && int.TryParse(parts[4],out int wheel))
                            await hid.SendMouseAsync(Math.Clamp(dx,-32767,32767),Math.Clamp(dy,-32767,32767),(byte)(buttons&7),Math.Clamp(wheel,-127,127));
                        else if (parts[0] == "KEY" && hid.IsConnected && boundClient.Length>0 && hid.TargetClientId==boundClient && parts.Length == 3 && byte.TryParse(parts[1],out byte modifier) && byte.TryParse(parts[2],out byte usage))
                            await hid.SendKeyboardAsync(modifier,usage == 0 ? [] : [usage]);
                        else if (parts[0] == "HOME" && hid.IsConnected && boundClient.Length>0 && hid.TargetClientId==boundClient) await hid.SendIphoneSystemShortcutAsync(0x0b);
                        else if (parts[0] == "RECENT" && hid.IsConnected && boundClient.Length>0 && hid.TargetClientId==boundClient) await hid.SendIphoneAppSwitcherAsync();
                    } catch (OperationCanceledException) { break; }
                    catch { Error("本次操作未完成，请返回后重新连接。"); }
                }
                if (DateTime.UtcNow >= nextPoll) {
                    nextPoll = DateTime.UtcNow.AddMilliseconds(assistant!=null ? 35 : directEntry && receiverRunning ? 100 : 500);
                    if (directEntry) {
                        if (receiverRunning || assistant!=null) {
                            try { await PollOneTap(); }
                            catch (Exception) when (!stop.IsCancellationRequested) { CancelUpgrade("unavailable"); }
                        }
                    } else if (handle == null) {
                        // Retain indices for the displayed list until the next full snapshot.
                        NativeDeviceInfo[] found;
                        try { found = (wireless ? core.GetWirelessDevices() : core.GetDevices()).ToArray(); }
                        catch (UsbDeviceRefreshDeferredException) { found = devices; }
                        var snapshot = string.Join("\n",found.Select(d=>d.Udid+"|"+d.Name+"|"+d.State));
                        if (snapshot != deviceSnapshot || oldState == -1) {
                            devices = found; deviceSnapshot = snapshot; oldState = 0;
                            Emit("DEVICES " + (++deviceRevision) + " " + string.Join(" ",devices.Select(d=>Encode(string.IsNullOrWhiteSpace(d.Name)?"iPhone":d.Name))));
                        }
                        if(wireless) { var receiver = core.GetWirelessReceiverStatus(); Emit("RECEIVER " + (receiver.Ready?"1":"0")); }
                    } else {
                        var state = core.GetDeviceSessionStatus(handle);
                        if((int)state.State != oldState || state.Width != oldWidth || state.Height != oldHeight) {
                            oldState=(int)state.State;oldWidth=(int)state.Width;oldHeight=(int)state.Height;
                            if(state.State == CaptureState.Streaming) Emit($"STREAM {state.Width} {state.Height}");
                            else if(state.State is CaptureState.Error or CaptureState.Stopped) { Error(string.IsNullOrWhiteSpace(state.Message)?"手机连接已断开，请返回后重新连接。":CaptureHelp(state.Message, wireless)); return 1; }
                        }
                    }
                    if (bluetoothStarted) {
                        var found = await hid.GetSubscribedClientInfosAsync();
                        string snapshot=string.Join("\n",found.Select(c=>c.Id+"|"+c.Name));
                        if(snapshot!=clientSnapshot) { clients=found;clientSnapshot=snapshot;Emit("CLIENTS "+(++clientRevision)+" "+string.Join(" ",clients.Select(c=>Encode(c.DisplayName)))); }
                        Emit("CONTROL " + (hid.IsConnected&&boundClient.Length>0&&hid.TargetClientId==boundClient?"1":"0"));
                    }
                }
                using var wake=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                wake.CancelAfter(Math.Clamp((int)(nextPoll-DateTime.UtcNow).TotalMilliseconds,1,500));
                try {await commands.Reader.WaitToReadAsync(wake.Token);}
                catch(OperationCanceledException) when(!stop.IsCancellationRequested) { }
            }
        } catch(OperationCanceledException) { }
        catch { Error("iPhone 连接异常，请返回后重试或导出诊断。"); }
        finally {
            stop.Cancel();
            try{await StopTouchAsync();}catch{}
            try { await hid.ReleaseAllAsync(); } catch { }
            if(handle != null) {
                NativeCore.DetachDevicePreview(handle,view);
                try { core.StopDeviceSession(handle); } catch { }
                core.DestroyDeviceSession(handle);
            }
            if(receiverRunning) core.StopWirelessReceiver();
        }
        return 0;
    }
}
