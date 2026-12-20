// GPL-3.0-only. Device identities stay in the current Windows user's profile.
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IPhoneMirror.App;

internal sealed class EnclavePhoneBindings(string profileDirectory)
{
    private const int Capacity = 32;
    private const string AirPlayPrefix = "airplay://";
    private static readonly Regex AppleUdid = new("\\A(?:[0-9a-f]{8}-?[0-9a-f]{16}|[0-9a-f]{40})\\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex BindingKey = new("\\A[0-9A-F]{64}\\z", RegexOptions.CultureInvariant);
    private readonly string path = Path.Combine(profileDirectory, "touch-bindings.json");
    private readonly string preferred = Path.Combine(profileDirectory, "wireless-target.json");

    internal static bool IsAppleUdid(string? value) => value is not null && AppleUdid.IsMatch(value);

    // Legacy bindings were explicitly confirmed over USB. Never choose by
    // name, IP, discovery order, or arbitrary dictionary order.
    internal string? DirectTarget()
    {
        try
        {
            using var file = File.OpenRead(preferred);
            if (file.Length > 256) return null;
            var id = JsonSerializer.Deserialize<string>(file);
            return IsAppleUdid(id) ? id : null;
        }
        catch (FileNotFoundException)
        {
            var known = Load();
            return known.Count == 1 ? known.Values.Single() : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (JsonException) { return null; }
    }

    internal void SaveDirectTarget(string? udid)
    {
        if (udid != null && !IsAppleUdid(udid)) throw new InvalidDataException();
        Directory.CreateDirectory(profileDirectory);
        // Explicitly clearing the target must not revive a legacy preference.
        var temporary = preferred + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(file, udid);
            File.Move(temporary, preferred, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    internal string? Resolve(string mirrorId, bool airPlay)
    {
        if (!airPlay) return IsAppleUdid(mirrorId) ? mirrorId : null;
        var key = GetKey(mirrorId);
        return key is not null && Load().TryGetValue(key, out var udid) ? udid : null;
    }

    // The caller invokes this only after explicit USB selection and verified bridge readiness.
    internal void Remember(string mirrorId, string udid)
    {
        var key = GetKey(mirrorId);
        if (key is null || !IsAppleUdid(udid)) return;
        var bindings = Load();
        foreach (var previous in bindings.Where(p => SameAppleDevice(p.Value, udid)).ToArray())
            bindings.Remove(previous.Key);
        bindings.Remove(key);
        if (bindings.Count >= Capacity) bindings.Remove(bindings.Keys.First());
        bindings.Add(key, udid);

        Directory.CreateDirectory(profileDirectory);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(file, bindings);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private Dictionary<string, string> Load()
    {
        try
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (file.Length > 8192) return [];
            var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(file);
            if (entries is not null && entries.Count <= Capacity &&
                entries.All(entry => BindingKey.IsMatch(entry.Key) && IsAppleUdid(entry.Value)) &&
                entries.Values.Select(NormalizeAppleId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == entries.Count)
                return entries;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }
        return [];
    }

    private static string NormalizeAppleId(string value) => value.Replace("-", "", StringComparison.Ordinal);
    internal static bool SameAppleDevice(string left, string right) =>
        NormalizeAppleId(left).Equals(NormalizeAppleId(right), StringComparison.OrdinalIgnoreCase);

    private static string? GetKey(string mirrorId)
    {
        if (!mirrorId.StartsWith(AirPlayPrefix, StringComparison.OrdinalIgnoreCase) ||
            mirrorId.Length <= AirPlayPrefix.Length || mirrorId.Length >= 128 ||
            mirrorId.Any(char.IsControl)) return null;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(mirrorId.ToUpperInvariant())));
    }
}
