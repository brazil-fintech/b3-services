using System;
using System.Collections.Generic;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet;

/// <summary>
/// Decides whether a server's host key is one the caller expects.
/// </summary>
/// <remarks>
/// <para>
/// SSH.NET trusts any host key unless the application says otherwise, which makes an unpinned SFTP session
/// vulnerable to an active man-in-the-middle on first connect. Pinning fingerprints closes that, and
/// keeping the comparison here — as a pure function over strings — means the security-critical decision is
/// unit-tested rather than only exercised against a live server.
/// </para>
/// <para>
/// Fingerprints are SHA-256, base64-encoded, as printed by <c>ssh-keyscan -t rsa host | ssh-keygen -lf -</c>.
/// The <c>SHA256:</c> prefix and trailing base64 padding are both optional.
/// </para>
/// </remarks>
public static class B3SftpHostKeyVerifier
{
    private const string Sha256Prefix = "SHA256:";

    /// <summary>Whether an empty set of expected fingerprints means "trust anything".</summary>
    /// <remarks>
    /// It does, deliberately: pinning is opt-in so that the package stays usable against a host whose key
    /// the operator has not yet captured. <see cref="IsTrusted"/> returning <see langword="true"/> for an
    /// empty set is therefore a decision, not an oversight.
    /// </remarks>
    public static bool EmptyMeansTrustAny => true;

    /// <summary>Whether a presented fingerprint matches one of the expected ones.</summary>
    /// <param name="presentedSha256Base64">The base64 SHA-256 fingerprint the server presented.</param>
    /// <param name="expectedFingerprints">
    /// The fingerprints the caller pinned. Empty or null trusts any key, per <see cref="EmptyMeansTrustAny"/>.
    /// </param>
    public static bool IsTrusted(string? presentedSha256Base64, IReadOnlyCollection<string>? expectedFingerprints)
    {
        if (expectedFingerprints is null || expectedFingerprints.Count == 0)
        {
            return EmptyMeansTrustAny;
        }

        var presented = Canonicalise(presentedSha256Base64);
        if (presented.Length == 0)
        {
            return false;
        }

        foreach (var expected in expectedFingerprints)
        {
            var candidate = Canonicalise(expected);
            if (candidate.Length > 0 && string.Equals(candidate, presented, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Reduces a fingerprint to a comparable form: no <c>SHA256:</c> prefix, no base64 padding, no
    /// surrounding whitespace.
    /// </summary>
    /// <remarks>
    /// The comparison stays case-sensitive because base64 is; lower-casing would collide distinct keys.
    /// </remarks>
    public static string Canonicalise(string? fingerprint)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
        {
            return string.Empty;
        }

        var value = fingerprint!.Trim();

        if (value.StartsWith(Sha256Prefix, StringComparison.OrdinalIgnoreCase))
        {
            value = value.Substring(Sha256Prefix.Length);
        }

        return value.TrimEnd('=');
    }
}
