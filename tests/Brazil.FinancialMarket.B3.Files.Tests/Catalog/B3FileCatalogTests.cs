using System;
using System.Linq;
using Brazil.FinancialMarket.B3.Files.Catalog;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Parsing;

namespace Brazil.FinancialMarket.B3.Files.Tests.Catalog;

public sealed class B3FileCatalogTests
{
    private static readonly B3Dataset<B3DelimitedRecord> Rows = new B3Dataset<B3DelimitedRecord>("test.rows");
    private static readonly B3Dataset<string> Lines = new B3Dataset<string>("test.lines");

    private static B3FileCatalogBuilder Builder() => new B3FileCatalogBuilder();

    [Fact]
    public void A_registered_dataset_can_be_resolved_by_key()
    {
        var catalog = Builder()
            .Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited(), "daily rows")
            .Build();

        Assert.True(catalog.TryGet(Rows, out var registration));
        Assert.Equal("Rows/20260828.txt", registration!.ResolvePath(new TradeDate(2026, 8, 28)));
        Assert.Equal("daily rows", registration.Description);
    }

    [Fact]
    public void An_unregistered_dataset_is_reported_as_missing()
    {
        var catalog = Builder().Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited()).Build();

        Assert.False(catalog.TryGet(Lines, out var registration));
        Assert.Null(registration);
        Assert.False(catalog.Contains(Lines));
    }

    [Fact]
    public void Get_throws_a_descriptive_error_for_an_unregistered_dataset()
    {
        var catalog = Builder().Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited()).Build();

        var ex = Assert.Throws<B3DatasetNotRegisteredException>(() => catalog.Get(Lines));
        Assert.Equal("test.lines", ex.DatasetName);
    }

    [Fact]
    public void Lookup_by_name_ignores_case_and_does_not_need_the_record_type()
    {
        var catalog = Builder().Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited()).Build();

        Assert.True(catalog.TryGetByName("TEST.ROWS", out var registration));
        Assert.Equal(typeof(B3DelimitedRecord), registration!.DatasetCore.RecordType);
        Assert.False(catalog.TryGetByName("nope", out _));
    }

    [Fact]
    public void Lookup_by_the_same_name_but_a_different_record_type_does_not_match()
    {
        var catalog = Builder().Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited()).Build();
        var impostor = new B3Dataset<string>("test.rows");

        Assert.False(catalog.TryGet(impostor, out _));
    }

    [Fact]
    public void Registrations_exposes_everything_registered()
    {
        var catalog = Builder()
            .Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited())
            .Add(Lines, "Lines/{yyyyMMdd}.txt", B3Parsers.SingleValue(static text => text))
            .Build();

        Assert.Equal(
            new[] { "test.lines", "test.rows" },
            catalog.Registrations.Select(r => r.DatasetCore.Name).OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void Registering_the_same_name_twice_is_rejected_by_default()
    {
        var builder = Builder().Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited());

        Assert.Throws<InvalidOperationException>(
            () => builder.Add(Rows, "Other/{yyyyMMdd}.txt", B3Parsers.Delimited()));
    }

    [Fact]
    public void Replace_repoints_an_existing_dataset()
    {
        var catalog = Builder()
            .Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited())
            .Replace(Rows, "Mirror/{yyyyMMdd}.txt", B3Parsers.Delimited())
            .Build();

        Assert.Equal("Mirror/20260828.txt", catalog.Get(Rows).ResolvePath(new TradeDate(2026, 8, 28)));
        Assert.Single(catalog.Registrations);
    }

    [Fact]
    public void Replace_registers_a_dataset_that_was_not_there_before()
    {
        var catalog = Builder().Replace(Rows, "Mirror/{yyyyMMdd}.txt", B3Parsers.Delimited()).Build();

        Assert.True(catalog.Contains(Rows));
    }

    [Fact]
    public void Remove_drops_a_registration_and_reports_whether_it_was_there()
    {
        var builder = Builder().Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited());

        Assert.True(builder.Remove("test.rows"));
        Assert.False(builder.Remove("test.rows"));
        Assert.Empty(builder.Build().Registrations);
    }

    [Fact]
    public void The_built_catalog_is_a_snapshot_that_later_builder_changes_do_not_affect()
    {
        var builder = Builder().Add(Rows, "Rows/{yyyyMMdd}.txt", B3Parsers.Delimited());
        var catalog = builder.Build();

        builder.Add(Lines, "Lines/{yyyyMMdd}.txt", B3Parsers.SingleValue(static text => text));

        Assert.Single(catalog.Registrations);
    }

    [Fact]
    public void Builder_rejects_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => Builder().Add(null!, "x", B3Parsers.Delimited()));
        Assert.Throws<ArgumentNullException>(() => Builder().Add(Rows, (B3PathTemplate)null!, B3Parsers.Delimited()));
        Assert.Throws<ArgumentNullException>(() => Builder().Add(Rows, "x", null!));
    }

    [Fact]
    public void An_empty_catalog_resolves_nothing()
    {
        var catalog = Builder().Build();

        Assert.Empty(catalog.Registrations);
        Assert.False(catalog.TryGetByName("anything", out _));
    }
}
