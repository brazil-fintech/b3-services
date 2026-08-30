namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet;

/// <summary>Remote path arithmetic for SFTP, which always uses forward slashes.</summary>
public static class B3SftpPath
{
    /// <summary>Strips leading and trailing separators and normalises backslashes.</summary>
    public static string Normalise(string? path) =>
        string.IsNullOrWhiteSpace(path) ? string.Empty : path!.Replace('\\', '/').Trim().Trim('/');

    /// <summary>Joins two remote path segments with exactly one forward slash.</summary>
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
}
