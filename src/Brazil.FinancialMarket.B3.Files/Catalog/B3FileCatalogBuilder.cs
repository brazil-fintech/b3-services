using System;
using System.Collections.Generic;
using System.Linq;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Parsing;

namespace Brazil.FinancialMarket.B3.Files.Catalog;

/// <summary>
/// Builds a <see cref="B3FileCatalog"/>. This is the surface a host uses to declare which datasets its
/// application knows about, and to repoint or override the ones the library ships.
/// </summary>
public sealed class B3FileCatalogBuilder
{
    private readonly Dictionary<string, B3DatasetRegistration> _registrations =
        new Dictionary<string, B3DatasetRegistration>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a dataset.</summary>
    /// <typeparam name="TRecord">The record type produced.</typeparam>
    /// <param name="dataset">The dataset key.</param>
    /// <param name="pathTemplate">Where the file lives, for example <c>MediaCDI/{yyyyMMdd}.txt</c>.</param>
    /// <param name="parser">The parser that turns the file into records.</param>
    /// <param name="description">A human-readable description, surfaced by diagnostics.</param>
    /// <exception cref="InvalidOperationException">
    /// A dataset with the same name is already registered. Use <see cref="Replace{TRecord}"/> to override
    /// one deliberately — an accidental double registration is almost always a wiring bug.
    /// </exception>
    public B3FileCatalogBuilder Add<TRecord>(
        B3Dataset<TRecord> dataset,
        B3PathTemplate pathTemplate,
        IB3FileParser<TRecord> parser,
        string? description = null)
    {
        var registration = CreateRegistration(dataset, pathTemplate, parser, description);

        if (_registrations.ContainsKey(registration.Dataset.Name))
        {
            throw new InvalidOperationException(
                $"Dataset '{registration.Dataset.Name}' is already registered. Call Replace(...) to override it.");
        }

        _registrations.Add(registration.Dataset.Name, registration);
        return this;
    }

    /// <summary>Registers a dataset, overwriting any existing registration with the same name.</summary>
    public B3FileCatalogBuilder Replace<TRecord>(
        B3Dataset<TRecord> dataset,
        B3PathTemplate pathTemplate,
        IB3FileParser<TRecord> parser,
        string? description = null)
    {
        var registration = CreateRegistration(dataset, pathTemplate, parser, description);
        _registrations[registration.Dataset.Name] = registration;
        return this;
    }

    /// <summary>Adds a pre-built registration.</summary>
    public B3FileCatalogBuilder Add(B3DatasetRegistration registration)
    {
        if (registration is null)
        {
            throw new ArgumentNullException(nameof(registration));
        }

        if (_registrations.ContainsKey(registration.DatasetCore.Name))
        {
            throw new InvalidOperationException(
                $"Dataset '{registration.DatasetCore.Name}' is already registered. Call Replace(...) to override it.");
        }

        _registrations.Add(registration.DatasetCore.Name, registration);
        return this;
    }

    /// <summary>Removes a registration by dataset name.</summary>
    /// <returns><see langword="true"/> when a registration was removed.</returns>
    public bool Remove(string datasetName) =>
        !string.IsNullOrWhiteSpace(datasetName) && _registrations.Remove(datasetName);

    /// <summary>Whether a dataset name is currently registered.</summary>
    public bool Contains(string datasetName) =>
        !string.IsNullOrWhiteSpace(datasetName) && _registrations.ContainsKey(datasetName);

    /// <summary>Builds an immutable catalog from the current registrations.</summary>
    public B3FileCatalog Build() => new B3FileCatalog(_registrations.Values.ToArray());

    private static B3DatasetRegistration<TRecord> CreateRegistration<TRecord>(
        B3Dataset<TRecord> dataset,
        B3PathTemplate pathTemplate,
        IB3FileParser<TRecord> parser,
        string? description)
    {
        if (dataset is null)
        {
            throw new ArgumentNullException(nameof(dataset));
        }

        if (pathTemplate is null)
        {
            throw new ArgumentNullException(nameof(pathTemplate));
        }

        if (parser is null)
        {
            throw new ArgumentNullException(nameof(parser));
        }

        return new B3DatasetRegistration<TRecord>(dataset, pathTemplate, parser, description);
    }
}
