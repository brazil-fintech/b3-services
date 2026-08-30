using Brazil.FinancialMarket.B3.Files.Transfer.SshNet;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet.Tests;

public sealed class B3SftpHostKeyVerifierTests
{
    private const string Presented = "n3xVHDPn0zM7Yk6cU9nVN3fRXqUcvJ9wZ4uH1sVtQ2A=";

    [Fact]
    public void An_exactly_matching_fingerprint_is_trusted()
    {
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { Presented }));
    }

    [Fact]
    public void A_pinned_fingerprint_may_carry_the_sha256_prefix()
    {
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { "SHA256:" + Presented }));
        Assert.True(B3SftpHostKeyVerifier.IsTrusted("SHA256:" + Presented, new[] { Presented }));
    }

    [Fact]
    public void Base64_padding_is_ignored_on_both_sides()
    {
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { Presented.TrimEnd('=') }));
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented.TrimEnd('='), new[] { Presented }));
    }

    [Fact]
    public void Surrounding_whitespace_is_ignored()
    {
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { "  " + Presented + "  " }));
    }

    [Fact]
    public void Any_one_of_several_pinned_fingerprints_is_enough()
    {
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { "other=", Presented, "another=" }));
    }

    [Fact]
    public void A_different_fingerprint_is_rejected()
    {
        Assert.False(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { "d1ff3r3ntF1ng3rpr1nt0000000000000000000000A=" }));
    }

    [Fact]
    public void The_comparison_is_case_sensitive_because_base64_is()
    {
        Assert.False(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { Presented.ToUpperInvariant() }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_presented_fingerprint_is_rejected_when_pinning_is_on(string? presented)
    {
        Assert.False(B3SftpHostKeyVerifier.IsTrusted(presented, new[] { Presented }));
    }

    [Fact]
    public void A_blank_pinned_entry_never_matches()
    {
        Assert.False(B3SftpHostKeyVerifier.IsTrusted(Presented, new[] { "   ", "SHA256:" }));
    }

    [Fact]
    public void Pinning_is_opt_in_so_an_empty_set_trusts_any_key()
    {
        Assert.True(B3SftpHostKeyVerifier.EmptyMeansTrustAny);
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented, System.Array.Empty<string>()));
        Assert.True(B3SftpHostKeyVerifier.IsTrusted(Presented, null));
    }

    [Theory]
    [InlineData("SHA256:abc==", "abc")]
    [InlineData("sha256:abc", "abc")]
    [InlineData("  abc==  ", "abc")]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void Canonicalise_strips_the_prefix_padding_and_whitespace(string? input, string expected)
    {
        Assert.Equal(expected, B3SftpHostKeyVerifier.Canonicalise(input));
    }
}
