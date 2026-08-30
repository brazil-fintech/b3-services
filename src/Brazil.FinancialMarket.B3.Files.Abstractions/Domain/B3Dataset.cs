using System;

namespace Brazil.FinancialMarket.B3.Files.Domain;

/// <summary>
/// Identifies a published dataset. It is a key, not a configuration: it says <em>what</em> the caller
/// wants, while the catalog decides <em>where</em> the file lives and <em>how</em> it is parsed.
/// </summary>
/// <remarks>
/// Splitting the two means a consumer's call sites reference a stable, compile-time symbol
/// (<c>B3PublicDatasets.DiRateAverage</c>) while remote paths stay configuration that operations can change
/// per environment without a recompile.
/// </remarks>
public abstract class B3Dataset : IEquatable<B3Dataset>
{
    /// <summary>Initialises a new dataset key.</summary>
    /// <param name="name">A stable, unique identifier such as <c>cetip.media-cdi</c>.</param>
    /// <param name="recordType">The CLR type each parsed record is projected onto.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or blank.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="recordType"/> is null.</exception>
    protected B3Dataset(string name, Type recordType)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A dataset name must not be blank.", nameof(name));
        }

        Name = name;
        RecordType = recordType ?? throw new ArgumentNullException(nameof(recordType));
    }

    /// <summary>The stable, unique identifier of the dataset.</summary>
    public string Name { get; }

    /// <summary>The CLR type each parsed record is projected onto.</summary>
    public Type RecordType { get; }

    /// <inheritdoc />
    public bool Equals(B3Dataset? other) =>
        other is not null &&
        StringComparer.OrdinalIgnoreCase.Equals(Name, other.Name) &&
        RecordType == other.RecordType;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as B3Dataset);

    /// <inheritdoc />
    public override int GetHashCode() =>
        unchecked((StringComparer.OrdinalIgnoreCase.GetHashCode(Name) * 397) ^ RecordType.GetHashCode());

    /// <inheritdoc />
    public override string ToString() => $"{Name} -> {RecordType.Name}";
}

/// <summary>A dataset key whose records are projected onto <typeparamref name="TRecord"/>.</summary>
/// <typeparam name="TRecord">The record type produced when the dataset is read.</typeparam>
public sealed class B3Dataset<TRecord> : B3Dataset
{
    /// <summary>Initialises a new dataset key.</summary>
    /// <param name="name">A stable, unique identifier such as <c>cetip.media-cdi</c>.</param>
    public B3Dataset(string name)
        : base(name, typeof(TRecord))
    {
    }
}
