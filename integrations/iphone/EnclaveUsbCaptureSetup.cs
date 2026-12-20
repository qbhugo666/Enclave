// GPL-3.0-only. Client for the packaged iPhoneMirror driver's presentation-free setup entry.
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace IPhoneMirror.App;

internal enum WiredDriverStatus
{
    Ready, Deferred, Replug, Restart, Cancelled, AppleRequired, Disconnected, Busy, ComponentUnavailable, Failed
}

internal sealed class EnclaveUsbCaptureSetup(
    Func<string, string, CancellationToken, Task<EnclaveUsbCaptureSetup.DriverReply>>? request = null)
{
    private const string DriverFile = "iPhoneMirror.Driver.exe";
    private const string DriverHash = "9C57F1EE5AC673C4AC820DB10471B3ACA6D4F679E73B6F6380F5B6BCE6B19F31";
    private readonly Func<string, string, CancellationToken, Task<DriverReply>> call = request ?? RunDriverAsync;

    internal sealed record DriverDevice(string Serial, bool Healthy, bool FilterInstalled);
    internal sealed record DriverStack(bool AppleReady, bool UsbFilesMatch, bool UsbRunning);
    internal sealed record DriverReply(string Stage, bool Success, string? Detail = null,
        DriverDevice[]? Devices = null, DriverStack? Environment = null);

    internal async Task<WiredDriverStatus> PrepareAsync(string? udid, bool inspectOnly, Action installing,
        CancellationToken token)
    {
        try
        {
            var report = await call("diagnose", "", token);
            token.ThrowIfCancellationRequested();
            if (report is not { Stage: "Result", Success: true, Devices: { } devices, Environment: { } stack })
                return WiredDriverStatus.Failed;
            if (inspectOnly) return WiredDriverStatus.Ready;

            var candidates = udid is null ? devices : devices.Where(device => string.Equals(
                device.Serial, udid.Replace("-", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase)).ToArray();
            if (candidates.Length != 1)
                return udid is null ? WiredDriverStatus.Deferred : WiredDriverStatus.Disconnected;
            var target = candidates[0];
            if (target.Serial is null || target.Serial.Length is < 8 or > 40 ||
                !target.Serial.All(char.IsAsciiLetterOrDigit)) return WiredDriverStatus.Disconnected;
            if (!stack.AppleReady) return WiredDriverStatus.AppleRequired;
            if (target is { Healthy: true, FilterInstalled: true } && stack.UsbFilesMatch && stack.UsbRunning)
                return WiredDriverStatus.Ready;

            installing();
            var result = await call("prepare", target.Serial, token);
            token.ThrowIfCancellationRequested();
            return result switch
            {
                { Stage: "Result", Success: true } => WiredDriverStatus.Ready,
                { Stage: "Replug" } => WiredDriverStatus.Replug,
                { Stage: "Restart" } => WiredDriverStatus.Restart,
                { Stage: "Disconnected" } => WiredDriverStatus.Disconnected,
                { Stage: "Busy" } => WiredDriverStatus.Busy,
                { Stage: "Cancelled" } or { Stage: "DriverFailed", Detail: "用户取消了 Windows 管理员授权。" }
                    => WiredDriverStatus.Cancelled,
                { Stage: "AppleFailed" } => WiredDriverStatus.AppleRequired,
                _ => WiredDriverStatus.Failed
            };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return WiredDriverStatus.Failed; }
        catch (DriverBundleException) { return WiredDriverStatus.ComponentUnavailable; }
        catch (Exception error) when (error is IOException or Win32Exception or JsonException or InvalidOperationException)
        { return WiredDriverStatus.Failed; }
    }

    internal static int VerifyBundle()
    {
        try { using var image = OpenVerifiedImage(); Console.WriteLine("IOS_USB_CAPTURE=PayloadVerified"); return 0; }
        catch (DriverBundleException) { Console.WriteLine("IOS_USB_CAPTURE=ComponentUnavailable"); return 20; }
    }

    internal static async Task<int> RunInstallerAsync(bool inspectOnly)
    {
        var status = await new EnclaveUsbCaptureSetup().PrepareAsync(null, inspectOnly,
            () => Console.WriteLine("IOS_USB_CAPTURE=Preparing"), CancellationToken.None);
        Console.WriteLine("IOS_USB_CAPTURE=" + status);
        return status switch
        {
            WiredDriverStatus.Ready or WiredDriverStatus.Deferred => 0,
            WiredDriverStatus.Restart => 10,
            WiredDriverStatus.Cancelled => 11,
            WiredDriverStatus.Replug => 12,
            _ => 20
        };
    }

    private sealed class DriverBundleException : IOException;
    private static FileStream OpenVerifiedImage()
    {
        FileStream image;
        try { image = new FileStream(Path.Combine(AppContext.BaseDirectory, DriverFile), FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw new DriverBundleException(); }
        try
        {
            if (Convert.ToHexString(SHA256.HashData(image)) != DriverHash) throw new DriverBundleException();
            return image;
        }
        catch { image.Dispose(); throw; }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint processId);

    private static async Task<DriverReply> RunDriverAsync(string command, string serial, CancellationToken token)
    {
        bool installing = command == "prepare";
        token.ThrowIfCancellationRequested();
        using var image = OpenVerifiedImage();
        var id = Guid.NewGuid().ToString("N");
        using var pipe = new NamedPipeServerStream("iPhoneMirror.setup." + id, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var start = new ProcessStartInfo(image.Name) {
            WorkingDirectory = AppContext.BaseDirectory, UseShellExecute = false, CreateNoWindow = true
        };
        foreach (var argument in new[] { "--first-run-pipe", id, command, serial, "--language", "zh-CN" })
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("Driver setup could not start.");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await pipe.WaitForConnectionAsync(timeout.Token);
            if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var peer) || peer != process.Id)
                throw new IOException("Driver setup connected from an unexpected process.");
            timeout.CancelAfter(installing ? TimeSpan.FromMinutes(12) : TimeSpan.FromSeconds(45));
            using var reader = new StreamReader(pipe, leaveOpen: true);
            DriverReply? reply = null;
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                if (line.Length > 65536) throw new InvalidDataException("Oversized driver setup response.");
                reply = JsonSerializer.Deserialize<DriverReply>(line) ?? throw new InvalidDataException("Invalid driver setup response.");
            }
            await process.WaitForExitAsync(timeout.Token);
            if (reply is null || (process.ExitCode == 0) != (reply.Success || reply.Stage == "Replug"))
                throw new IOException("Driver setup did not report a consistent result.");
            return reply;
        }
        catch
        {
            // EOF requests the upstream operation's cooperative cancellation and rollback.
            // Only the read-only process can be stopped directly.
            pipe.Dispose();
            if (!installing && !process.HasExited)
            {
                try { process.Kill(); }
                catch (InvalidOperationException) when (process.HasExited) { }
            }
            throw;
        }
    }
}
