// GPL-3.0-only. The first-use command is separate from ordinary touch sessions.
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using IPhoneMirror.App.Services;

namespace IPhoneMirror.App;

internal static class EnclaveUsbSetup
{
    internal static async Task<string?> RunAsync(string path, string udid, bool wireless, CancellationToken token)
    {
        if (!EnclavePhoneBindings.IsAppleUdid(udid)) return "device_identity_mismatch";
        if (!RuntimeBinaryIntegrity.VerifyUsbTouchBridgeRuntime(path, out _)) return "bridge_runtime_unavailable";
        var tools = Path.GetDirectoryName(path)!;
        var start = new ProcessStartInfo(path) {
            WorkingDirectory = tools, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var arg in new[] { "--prepare-usb", "--usb", "--udid", udid }) start.ArgumentList.Add(arg);
        if (wireless) start.ArgumentList.Add("--enable-wifi-sync");
        start.Environment["PATH"] = string.Join(Path.PathSeparator,
            AppContext.BaseDirectory, tools, Path.Combine(tools, "_internal"), Environment.GetEnvironmentVariable("PATH"));
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new IOException("Could not start USB setup.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(58));
        try {
            await process.WaitForExitAsync(deadline.Token);
            string failure = "apple_device_not_trusted";
            foreach (var line in (await output).Split('\n', StringSplitOptions.RemoveEmptyEntries)) {
                if (line.Length > 4096) continue;
                using var document = JsonDocument.Parse(line);
                var reply = document.RootElement;
                string? kind = reply.GetProperty("event").GetString();
                if (kind == "error" && reply.TryGetProperty("code", out var code)) failure = code.GetString() ?? failure;
                if (kind == "usb_prepared" && process.ExitCode == 0) {
                    string? target = reply.GetProperty("udid").GetString();
                    return EnclavePhoneBindings.IsAppleUdid(target) &&
                        string.Equals(target!.Replace("-", ""), udid.Replace("-", ""), StringComparison.OrdinalIgnoreCase)
                        ? null : "device_identity_mismatch";
                }
            }
            return failure;
        } catch (OperationCanceledException) when (!token.IsCancellationRequested) {
            return "apple_device_connection_timeout";
        } catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException) {
            return "bridge_runtime_unavailable";
        } finally {
            try {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            } catch (InvalidOperationException) { }
            await Task.WhenAll(output, errors);
        }
    }
}
