using System;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Catalog;

/// <summary>Convenience overloads over <see cref="IB3FileCatalog"/>.</summary>
public static class B3FileCatalogExtensions
{
    /// <summary>Looks up the registration for a dataset key, throwing when it is absent.</summary>
    /// <exception cref="B3DatasetNotRegisteredException">The dataset is not registered.</exception>
    public static B3DatasetRegistration<TRecord> Get<TRecord>(this IB3FileCatalog catalog, B3Dataset<TRecord> dataset)
    {
        if (catalog is null)
        {
            throw new ArgumentNullException(nameof(catalog));
        }

        if (dataset is null)
        {
            throw new ArgumentNullException(nameof(dataset));
        }

        if (!catalog.TryGet(dataset, out var registration))
        {
            throw B3DatasetNotRegisteredException.ForName(dataset.Name);
        }

        return registration;
    }

    /// <summary>Whether a dataset key is registered.</summary>
    public static bool Contains<TRecord>(this IB3FileCatalog catalog, B3Dataset<TRecord> dataset)
    {
        if (catalog is null)
        {
            throw new ArgumentNullException(nameof(catalog));
        }

        return catalog.TryGet(dataset, out _);
    }
}
