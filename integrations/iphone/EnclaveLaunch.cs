// This adapter is distributed under GPL-3.0-only with iPhoneMirror.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace IPhoneMirror.App;

internal static class EnclaveLaunch
{
    internal static string Transport { get; private set; } = "";
    internal static bool Wireless => Transport == "wireless";
    internal static bool Dark { get; private set; }
    internal static string ProfileDirectory => Environment.GetEnvironmentVariable("ENCLAVE_IOS_PROFILE") is { } directory &&
        Path.IsPathFullyQualified(directory) ? directory : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FeiDiKuai.iOSPreview", "iOS");
    private static int _engineReported;

    internal static bool Configure(string[] args)
    {
        if (args.Length != 3 || args[0] != "--enclave" ||
            args[1] is not ("usb" or "wireless") ||
            args[2] is not ("light" or "dark") ||
            !Console.IsInputRedirected || !Console.IsOutputRedirected)
            return false;
        Transport = args[1];
        Dark = args[2] == "dark";
        return true;
    }

    internal static void WindowReady() => Console.WriteLine("ENCLAVE_READY " + Transport);

    internal static void EngineReady()
    {
        if (Interlocked.Exchange(ref _engineReported, 1) == 0)
            Console.WriteLine("ENCLAVE_ENGINE " + Transport);
    }

    internal static void WatchParent(Application app)
    {
        _ = Task.Run(() =>
        {
            try
            {
                while (Console.ReadLine() is not null) { }
            }
            catch (IOException) { }
            app.Dispatcher.BeginInvoke(() =>
            {
                if (app.MainWindow is { } window) window.Close();
                else app.Shutdown();
            });
        });
    }
}
