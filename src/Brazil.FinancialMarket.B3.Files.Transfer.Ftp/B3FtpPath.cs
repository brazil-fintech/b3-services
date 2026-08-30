using System;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

/// <summary>Remote path arithmetic, kept in one place so joining rules cannot drift between call sites.</summary>
public static class B3FtpPath
{
    /// <summary>Joins two remote path segments with a single forward slash.</summary>
    /// <remarks>
    /// Either side may be empty, absolute, relative, or carry stray separators; the result never contains a
    /// doubled slash and never has a trailing one. A doubled slash is not cosmetic on FTP — some servers
    /// treat <c>//Public</c> as a different directory from <c>/Public</c>.
    /// </remarks>
    public static string Combine(string? left, string? right)
    {
        var head = Normalise(left);
        var tail = Normalise(right);

        if (head.Length == 0)
        {
            return tail;
        }

        return tail.Length == 0 ? head : head + "/" + tail;
    }

    /// <summary>Strips leading and trailing separators and normalises backslashes.</summary>
    public static string Normalise(string? path) =>
        string.IsNullOrWhiteSpace(path)
            ? string.Empty
            : path!.Replace('\\', '/').Trim().Trim('/');

    /// <summary>Builds the absolute FTP URI for a remote path under a root.</summary>
    /// <exception cref="ArgumentException">The resulting URI is not well formed.</exception>
    public static Uri BuildUri(string host, int port, string? rootPath, string? remotePath)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ArgumentException("Host must not be blank.", nameof(host));
        }

        var builder = new UriBuilder
        {
            Scheme = Uri.UriSchemeFtp,
            Host = host,
            Path = "/" + Combine(rootPath, remotePath),
        };

        if (port > 0)
        {
            builder.Port = port;
        }

        return builder.Uri;
    }
}
