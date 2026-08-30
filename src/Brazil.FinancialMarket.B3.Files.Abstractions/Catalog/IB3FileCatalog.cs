using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Catalog;

/// <summary>
/// The registry of known datasets: what the library can read, from where, and with which parser.
/// </summary>
/// <remarks>
/// Making the catalog a port rather than a static table is what lets a host add a dataset the library has
/// never heard of — or repoint an existing one at a mirror — without any change here.
/// </remarks>
public interface IB3FileCatalog
{
    /// <summary>Every registered dataset.</summary>
    IReadOnlyCollection<B3DatasetRegistration> Registrations { get; }

    /// <summary>Looks up the registration for a dataset key.</summary>
    /// <returns><see langword="true"/> when the dataset is registered.</returns>
    bool TryGet<TRecord>(B3Dataset<TRecord> dataset, [NotNullWhen(true)] out B3DatasetRegistration<TRecord>? registration);

    /// <summary>Looks up a registration by dataset name, without knowing its record type.</summary>
    /// <returns><see langword="true"/> when a dataset with that name is registered.</returns>
    bool TryGetByName(string name, [NotNullWhen(true)] out B3DatasetRegistration? registration);
}
