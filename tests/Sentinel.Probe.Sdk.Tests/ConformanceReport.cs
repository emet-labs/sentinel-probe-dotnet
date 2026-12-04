using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sentinel.Probe.Sdk.Tests;

// The executed-vector report (#489). With SENTINEL_CONFORMANCE_REPORT_DIR set, a conformance
// test writes <dir>/dotnet/<suite kind>/<part>.json once every case it lists has passed;
// tools/check-probe-sdk-conformance.py --executed counts the ids. Unset, nothing is written.
internal static class ConformanceReport
{
    private static readonly Regex Part = new("^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant);

    public static void Write(string suiteKind, string part, string formatVersion, IReadOnlyList<string> executed)
    {
        var root = Environment.GetEnvironmentVariable("SENTINEL_CONFORMANCE_REPORT_DIR");
        if (string.IsNullOrEmpty(root))
        {
            return;
        }
        if (!Part.IsMatch(part))
        {
            throw new ArgumentException("bad report part " + part, nameof(part));
        }
        var manifestPath = Path.Combine(AppContext.BaseDirectory, "probe-sdk-conformance", "manifest-v1.json");
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(manifestPath));
        var body = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["manifest_version"] = manifest.RootElement.GetProperty("format_version").GetString()!,
            ["format_version"] = formatVersion,
            ["executed"] = executed,
        });
        var directory = Path.Combine(root, "dotnet", suiteKind);
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, "." + part + "." + Environment.ProcessId + ".tmp");
        File.WriteAllText(temporary, body);
        File.Move(temporary, Path.Combine(directory, part + ".json"), overwrite: true);
    }
}
