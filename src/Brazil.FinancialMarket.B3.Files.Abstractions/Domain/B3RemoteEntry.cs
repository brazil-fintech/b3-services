using System;

namespace Brazil.FinancialMarket.B3.Files.Domain;

/// <summary>A single entry returned by a remote directory listing.</summary>
public sealed class B3RemoteEntry : IEquatable<B3RemoteEntry>
{
    /// <summary>Initialises a new listing entry.</summary>
    /// <param name="name">The entry name, without any directory component.</param>
    /// <param name="fullPath">The full remote path of the entry, using <c>/</c> as separator.</param>
    /// <param name="kind">Whether the entry is a file, a directory or a link.</param>
    /// <param name="length">The size in bytes, when the server reports one.</param>
    /// <param name="lastModifiedUtc">The last modification timestamp in UTC, when the server reports one.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> or <paramref name="fullPath"/> is null or blank.</exception>
    public B3RemoteEntry(
        string name,
        string fullPath,
        B3RemoteEntryKind kind,
        long? length = null,
        DateTimeOffset? lastModifiedUtc = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Entry name must not be blank.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(fullPath))
        {
            throw new ArgumentException("Entry path must not be blank.", nameof(fullPath));
        }

        Name = name;
        FullPath = fullPath;
        Kind = kind;
        Length = length;
        LastModifiedUtc = lastModifiedUtc;
    }

    /// <summary>The entry name, without any directory component.</summary>
    public string Name { get; }

    /// <summary>The full remote path of the entry.</summary>
    public string FullPath { get; }

    /// <summary>Whether the entry is a file, a directory or a link.</summary>
    public B3RemoteEntryKind Kind { get; }

    /// <summary>The size in bytes, or <see langword="null"/> when the server did not report one.</summary>
    public long? Length { get; }

    /// <summary>The last modification timestamp in UTC, or <see langword="null"/> when the server did not report one.</summary>
    public DateTimeOffset? LastModifiedUtc { get; }

    /// <summary>Whether this entry is a regular file.</summary>
    public bool IsFile => Kind == B3RemoteEntryKind.File;

    /// <summary>Whether this entry is a directory.</summary>
    public bool IsDirectory => Kind == B3RemoteEntryKind.Directory;

    /// <inheritdoc />
    public bool Equals(B3RemoteEntry? other) =>
        other is not null && Kind == other.Kind && StringComparer.Ordinal.Equals(FullPath, other.FullPath);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as B3RemoteEntry);

    /// <inheritdoc />
    public override int GetHashCode() =>
        unchecked((StringComparer.Ordinal.GetHashCode(FullPath) * 397) ^ (int)Kind);

    /// <inheritdoc />
    public override string ToString() => $"{Kind}: {FullPath}";
}
