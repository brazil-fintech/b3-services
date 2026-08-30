using System;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Parsing;

namespace Brazil.FinancialMarket.B3.Files.Catalog;

/// <summary>
/// Binds a dataset key to the remote location and the parser that realise it.
/// </summary>
/// <remarks>
/// The non-generic base exists so the catalog can expose a heterogeneous list of everything registered —
/// useful for diagnostics endpoints and for discovery tooling — while callers keep the typed view.
/// </remarks>
public abstract class B3DatasetRegistration
{
    private protected B3DatasetRegistration(B3Dataset dataset, B3PathTemplate pathTemplate, string? description)
    {
        DatasetCore = dataset ?? throw new ArgumentNullException(nameof(dataset));
        PathTemplate = pathTemplate ?? throw new ArgumentNullException(nameof(pathTemplate));
        Description = description;
    }

    /// <summary>The dataset key, as the non-generic base type.</summary>
    public B3Dataset DatasetCore { get; }

    /// <summary>Where the file lives on the remote server.</summary>
    public B3PathTemplate PathTemplate { get; }

    /// <summary>A human-readable description, surfaced by diagnostics.</summary>
    public string? Description { get; }

    /// <summary>Resolves the remote path for a reference date.</summary>
    public string ResolvePath(TradeDate date) => PathTemplate.Resolve(date);

    /// <inheritdoc />
    public override string ToString() => $"{DatasetCore.Name} @ {PathTemplate}";
}

/// <summary>A dataset registration with its typed parser.</summary>
/// <typeparam name="TRecord">The record type produced.</typeparam>
public sealed class B3DatasetRegistration<TRecord> : B3DatasetRegistration
{
    /// <summary>Initialises a new registration.</summary>
    /// <param name="dataset">The dataset key.</param>
    /// <param name="pathTemplate">Where the file lives on the remote server.</param>
    /// <param name="parser">The parser that turns the file into records.</param>
    /// <param name="description">A human-readable description.</param>
    public B3DatasetRegistration(
        B3Dataset<TRecord> dataset,
        B3PathTemplate pathTemplate,
        IB3FileParser<TRecord> parser,
        string? description = null)
        : base(dataset, pathTemplate, description)
    {
        Dataset = dataset;
        Parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    /// <summary>The dataset key.</summary>
    public B3Dataset<TRecord> Dataset { get; }

    /// <summary>The parser that turns the file into records.</summary>
    public IB3FileParser<TRecord> Parser { get; }
}
