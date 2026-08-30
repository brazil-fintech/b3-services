using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Catalog;

/// <summary>
/// The default catalog: an immutable snapshot of dataset registrations, safe to share as a singleton.
/// </summary>
/// <remarks>
/// Immutability is deliberate. A catalog that could change after the client was built would make the
/// resolution of a dataset depend on when it was asked for, which is exactly the kind of non-determinism
/// that makes a scheduled job fail once a month and never in a test.
/// </remarks>
public sealed class B3FileCatalog : IB3FileCatalog
{
    private readonly IReadOnlyDictionary<string, B3DatasetRegistration> _byName;

    /// <summary>Initialises a catalog from a set of registrations.</summary>
    /// <param name="registrations">The registrations to include.</param>
    /// <exception cref="ArgumentException">Two registrations share a dataset name.</exception>
    public B3FileCatalog(IEnumerable<B3DatasetRegistration> registrations)
    {
        if (registrations is null)
        {
            throw new ArgumentNullException(nameof(registrations));
        }

        var byName = new Dictionary<string, B3DatasetRegistration>(StringComparer.OrdinalIgnoreCase);
        foreach (var registration in registrations)
        {
            if (byName.ContainsKey(registration.DatasetCore.Name))
            {
                throw new ArgumentException(
                    $"Dataset '{registration.DatasetCore.Name}' is registered more than once.",
                    nameof(registrations));
            }

            byName.Add(registration.DatasetCore.Name, registration);
        }

        _byName = byName;
        Registrations = byName.Values.ToArray();
    }

    /// <summary>A catalog with nothing registered.</summary>
    public static B3FileCatalog Empty { get; } = new B3FileCatalog(Array.Empty<B3DatasetRegistration>());

    /// <inheritdoc />
    public IReadOnlyCollection<B3DatasetRegistration> Registrations { get; }

    /// <inheritdoc />
    public bool TryGet<TRecord>(
        B3Dataset<TRecord> dataset,
        [NotNullWhen(true)] out B3DatasetRegistration<TRecord>? registration)
    {
        if (dataset is null)
        {
            throw new ArgumentNullException(nameof(dataset));
        }

        // The record type is part of the identity check: two datasets may share a name across record
        // types only by mistake, and silently handing back the wrong parser would fail much later.
        if (_byName.TryGetValue(dataset.Name, out var found) && found is B3DatasetRegistration<TRecord> typed)
        {
            registration = typed;
            return true;
        }

        registration = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetByName(string name, [NotNullWhen(true)] out B3DatasetRegistration? registration)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            registration = null;
            return false;
        }

        return _byName.TryGetValue(name, out registration);
    }
}
