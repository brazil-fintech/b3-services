using System;
using Microsoft.Extensions.DependencyInjection;

namespace Brazil.FinancialMarket.B3.Files.DependencyInjection;

/// <summary>
/// The fluent surface returned by <see cref="B3FilesServiceCollectionExtensions.AddB3Files"/>.
/// </summary>
/// <remarks>
/// Integration packages (transports, observability adapters) hang their <c>Use...</c> extension methods off
/// this type. That is what keeps the core package free of any reference to Serilog, SSH.NET or any other
/// concrete stack while still giving the consumer one coherent configuration chain.
/// </remarks>
public sealed class B3FilesBuilder
{
    internal B3FilesBuilder(IServiceCollection services) =>
        Services = services ?? throw new ArgumentNullException(nameof(services));

    /// <summary>The underlying service collection.</summary>
    public IServiceCollection Services { get; }
}
