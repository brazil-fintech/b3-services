using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

/// <summary>
/// Turns the free-form output of the FTP <c>LIST</c> command into structured entries.
/// </summary>
/// <remarks>
/// <para>
/// <c>LIST</c> has no standard output format; a server prints whatever its operating system prints. The two
/// shapes that matter in practice are the Unix long listing (vsftpd, ProFTPD, pure-ftpd) and the DOS
/// listing (IIS). Both are handled here, and anything else falls back to treating the line as a bare name
/// so that a listing is degraded rather than lost.
/// </para>
/// <para>
/// This is a pure function over text, which is what makes the transport's only real logic testable without
/// a server.
/// </para>
/// </remarks>
public static class B3FtpListingParser
{
    // drwxr-xr-x   2 owner   group      4096 Aug 28 10:30 name
    // -rw-r--r--   1 owner   group      1024 Aug 28  2019 name with spaces.txt
    private static readonly Regex UnixLine = new Regex(
        @"^(?<kind>[-dl])(?<perm>[rwxsStTl-]{9})\s+\d+\s+\S+\s+(?:\S+\s+)?(?<size>\d+)\s+" +
        @"(?<month>[A-Za-z]{3})\s+(?<day>\d{1,2})\s+(?<time>[\d:]{4,5}|\d{4})\s+(?<name>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // 08-28-26  10:30AM       <DIR>          name
    // 08-28-26  10:30AM              1024 name
    private static readonly Regex DosLine = new Regex(
        @"^(?<date>\d{2}-\d{2}-\d{2,4})\s+(?<time>\d{2}:\d{2}(?:AM|PM))\s+(?:(?<dir><DIR>)|(?<size>\d+))\s+(?<name>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Parses a whole <c>LIST</c> response.</summary>
    /// <param name="listing">The raw response text.</param>
    /// <param name="directory">The directory the listing was taken from, used to build full paths.</param>
    /// <param name="now">The reference instant for year inference. Defaults to <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <returns>The entries that could be understood, in listing order.</returns>
    public static IReadOnlyList<B3RemoteEntry> Parse(string? listing, string directory, DateTimeOffset? now = null)
    {
        var entries = new List<B3RemoteEntry>();

        if (string.IsNullOrWhiteSpace(listing))
        {
            return entries;
        }

        var reference = now ?? DateTimeOffset.UtcNow;

        foreach (var line in listing!.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var entry = ParseLine(line, directory, reference);
            if (entry is not null)
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    /// <summary>Parses a single listing line.</summary>
    /// <returns>The entry, or <see langword="null"/> when the line carries no entry (noise, <c>.</c>, <c>..</c>).</returns>
    public static B3RemoteEntry? ParseLine(string? line, string directory, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        var trimmed = line!.TrimEnd();

        var unix = UnixLine.Match(trimmed);
        if (unix.Success)
        {
            return FromUnix(unix, directory, now);
        }

        var dos = DosLine.Match(trimmed);
        if (dos.Success)
        {
            return FromDos(dos, directory);
        }

        // Some servers answer NLST-style, one bare name per line. "total 48" is the Unix listing preamble.
        var bare = trimmed.Trim();
        if (bare.Length == 0 ||
            bare.StartsWith("total ", StringComparison.OrdinalIgnoreCase) ||
            IsSelfReference(bare))
        {
            return null;
        }

        return bare.Contains(" ") && bare.Split(' ').Length > 3
            ? null
            : new B3RemoteEntry(bare, B3FtpPath.Combine(directory, bare), B3RemoteEntryKind.Unknown);
    }

    private static B3RemoteEntry? FromUnix(Match match, string directory, DateTimeOffset now)
    {
        var kindChar = match.Groups["kind"].Value[0];
        var kind = kindChar switch
        {
            'd' => B3RemoteEntryKind.Directory,
            'l' => B3RemoteEntryKind.SymbolicLink,
            _ => B3RemoteEntryKind.File,
        };

        var name = match.Groups["name"].Value.Trim();

        if (kind == B3RemoteEntryKind.SymbolicLink)
        {
            // "link -> target": the entry is the link, the target is somebody else's problem.
            var arrow = name.IndexOf(" -> ", StringComparison.Ordinal);
            if (arrow >= 0)
            {
                name = name.Substring(0, arrow).TrimEnd();
            }
        }

        if (name.Length == 0 || IsSelfReference(name))
        {
            return null;
        }

        long? size = null;
        if (kind == B3RemoteEntryKind.File &&
            long.TryParse(match.Groups["size"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSize))
        {
            size = parsedSize;
        }

        return new B3RemoteEntry(
            name,
            B3FtpPath.Combine(directory, name),
            kind,
            size,
            ParseUnixTimestamp(match, now));
    }

    private static DateTimeOffset? ParseUnixTimestamp(Match match, DateTimeOffset now)
    {
        var monthName = match.Groups["month"].Value;
        var timeOrYear = match.Groups["time"].Value;

        if (!int.TryParse(match.Groups["day"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var day))
        {
            return null;
        }

        var month = Array.FindIndex(
            CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames,
            candidate => string.Equals(candidate, monthName, StringComparison.OrdinalIgnoreCase)) + 1;

        if (month is < 1 or > 12)
        {
            return null;
        }

        // A four-digit field is an explicit year; "HH:mm" means the file is recent and the year is implied.
        if (timeOrYear.Length == 4 && !timeOrYear.Contains(":"))
        {
            return int.TryParse(timeOrYear, NumberStyles.Integer, CultureInfo.InvariantCulture, out var year)
                ? Build(year, month, day, 0, 0)
                : null;
        }

        var parts = timeOrYear.Split(':');
        if (parts.Length != 2 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var hour) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var minute))
        {
            return null;
        }

        var candidate = Build(now.Year, month, day, hour, minute);

        // Servers omit the year for anything within the last six months, so a date ahead of "now" belongs
        // to the previous year rather than the future.
        if (candidate is not null && candidate > now.AddDays(1))
        {
            candidate = Build(now.Year - 1, month, day, hour, minute);
        }

        return candidate;
    }

    private static DateTimeOffset? Build(int year, int month, int day, int hour, int minute)
    {
        try
        {
            return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);
        }
        catch (ArgumentOutOfRangeException)
        {
            // 29 February in a non-leap year, or a malformed field that slipped through the regex.
            return null;
        }
    }

    private static B3RemoteEntry? FromDos(Match match, string directory)
    {
        var name = match.Groups["name"].Value.Trim();
        if (name.Length == 0 || IsSelfReference(name))
        {
            return null;
        }

        var isDirectory = match.Groups["dir"].Success;
        long? size = null;

        if (!isDirectory &&
            long.TryParse(match.Groups["size"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSize))
        {
            size = parsedSize;
        }

        DateTimeOffset? timestamp = null;
        var stamp = match.Groups["date"].Value + " " + match.Groups["time"].Value;
        foreach (var format in new[] { "MM-dd-yy hh:mmtt", "MM-dd-yyyy hh:mmtt" })
        {
            if (DateTime.TryParseExact(stamp, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                timestamp = new DateTimeOffset(parsed, TimeSpan.Zero);
                break;
            }
        }

        return new B3RemoteEntry(
            name,
            B3FtpPath.Combine(directory, name),
            isDirectory ? B3RemoteEntryKind.Directory : B3RemoteEntryKind.File,
            size,
            timestamp);
    }

    private static bool IsSelfReference(string name) =>
        string.Equals(name, ".", StringComparison.Ordinal) || string.Equals(name, "..", StringComparison.Ordinal);
}
