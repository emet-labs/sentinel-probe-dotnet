using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sentinel.Probe.Sdk.Emission;

namespace Sentinel.Probe.Sdk.Otlp;

/// <summary>
/// Keeps the sealed Sequence Epoch of one run for the next one, so a clean restart declares it as
/// its predecessor and needs no <c>rearm-activation</c> (EME-490). Use one file per source and
/// process, on storage that outlives the process, and delete it if Sentinel's store is reset.
/// </summary>
public static partial class EpochStateFile
{
    /// <summary>
    /// Reads and removes the file at <paramref name="path"/>. Pass the result as the allocator's
    /// previous epoch. Null when there is no file.
    /// </summary>
    /// <exception cref="IOException">The file cannot be taken; claim no predecessor.</exception>
    /// <exception cref="InvalidDataException">The content is not an epoch; claim no predecessor.</exception>
    public static ulong? Take(string path)
    {
        string content;
        try
        {
            content = File.ReadAllText(path);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }

        // Removed before use: a claim that cannot be consumed is not made.
        File.Delete(path);
        var text = content.Trim();
        return SavedEpoch().IsMatch(text)
            ? ulong.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture)
            : throw new InvalidDataException($"unreadable epoch state file: {path}");
    }

    /// <summary>
    /// Writes the current epoch to <paramref name="path"/> if it is sealed with
    /// attempted == last_emitted == complete_through and <paramref name="reports"/>, the result of
    /// the heartbeat's <c>ShutdownAsync</c>, show that Sentinel accepted that close. Call it after
    /// the span exporter has shut down, with the allocator's <c>Declaration()</c> from after that.
    /// </summary>
    /// <returns>Whether it wrote the file.</returns>
    public static bool Save(string path, SequenceDeclaration declared, IReadOnlyList<CompletenessReport> reports)
    {
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(reports);
        var sealedClose = declared.SealedAtUnixNanoseconds is not null
            && declared.CompleteThrough == declared.LastEmitted
            && declared.Attempted == declared.LastEmitted;
        var closed = reports.Any(report =>
            report.SequenceEpoch == declared.Epoch && report.CompleteThrough == declared.LastEmitted);
        if (!sealedClose || !closed || !reports.All(report => report.Accepted))
        {
            return false;
        }

        var temporary = path + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var writer = new StreamWriter(temporary, options))
        {
            writer.Write(declared.Epoch.ToString(CultureInfo.InvariantCulture) + "\n");
        }

        File.Move(temporary, path, overwrite: true);
        return true;
    }

    [GeneratedRegex(@"^[1-9][0-9]{0,18}\z")]
    private static partial Regex SavedEpoch();
}
