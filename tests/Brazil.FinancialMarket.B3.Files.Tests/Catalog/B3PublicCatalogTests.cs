using System.Linq;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Catalog;
using Brazil.FinancialMarket.B3.Files.Client;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Resilience;
using Brazil.FinancialMarket.B3.Files.Tests.Fakes;

namespace Brazil.FinancialMarket.B3.Files.Tests.Catalog;

public sealed class B3PublicCatalogTests
{
    private static readonly TradeDate Date = new TradeDate(2026, 8, 28);

    [Fact]
    public void Every_shipped_dataset_is_registered_with_a_description()
    {
        var catalog = B3PublicCatalog.CreateDefault();

        Assert.All(catalog.Registrations, r => Assert.False(string.IsNullOrWhiteSpace(r.Description)));
        Assert.Equal(3, catalog.Registrations.Count);
    }

    [Fact]
    public void The_shipped_paths_are_date_stamped()
    {
        var catalog = B3PublicCatalog.CreateDefault();

        Assert.Equal("MediaCDI/20260828.txt", catalog.Get(B3PublicDatasets.CdiAverageRate).ResolvePath(Date));
        Assert.Equal("IndiceDI/20260828.txt", catalog.Get(B3PublicDatasets.DiIndex).ResolvePath(Date));
        Assert.All(catalog.Registrations, r => Assert.True(r.PathTemplate.HasDateTokens));
    }

    [Fact]
    public async Task The_average_cdi_rate_file_is_scaled_to_an_annual_percentage()
    {
        var server = new FakeRemoteServer().AddFile("MediaCDI/20260828.txt", "01390000\n");
        var client = new B3FilesClient(server.Factory, B3PublicCatalog.CreateDefault(), retryPolicy: B3NoRetryPolicy.Instance);

        var rate = (await client.GetAsync(B3PublicDatasets.CdiAverageRate, Date)).Single();

        Assert.Equal(13.90000m, rate.AnnualRatePercent);
        Assert.Equal(0.1390000m, rate.AnnualRateFraction);
        Assert.Equal(Date, rate.Date);
    }

    [Fact]
    public async Task The_di_index_file_is_scaled_to_eight_decimal_places()
    {
        var server = new FakeRemoteServer().AddFile("IndiceDI/20260828.txt", "000000058975598");
        var client = new B3FilesClient(server.Factory, B3PublicCatalog.CreateDefault(), retryPolicy: B3NoRetryPolicy.Instance);

        var index = (await client.GetAsync(B3PublicDatasets.DiIndex, Date)).Single();

        Assert.Equal(0.58975598m, index.Value);
    }

    [Fact]
    public async Task The_raw_variant_keeps_the_published_digits()
    {
        var server = new FakeRemoteServer().AddFile("MediaCDI/20260828.txt", "01390000");
        var client = new B3FilesClient(server.Factory, B3PublicCatalog.CreateDefault(), retryPolicy: B3NoRetryPolicy.Instance);

        var value = (await client.GetAsync(B3PublicDatasets.CdiAverageRateRaw, Date)).Single();

        Assert.Equal("01390000", value.RawText);
        Assert.Equal(13.90000m, value.Value);
    }

    [Fact]
    public void The_shipped_registrations_can_be_added_to_a_populated_builder()
    {
        var catalog = new B3FileCatalogBuilder()
            .Add(new B3Dataset<string>("acme.thing"), "Acme/{yyyyMMdd}.txt", global::Brazil.FinancialMarket.B3.Files.Parsing.B3Parsers.SingleValue(static t => t))
            .AddPublicDatasets()
            .Build();

        Assert.Equal(4, catalog.Registrations.Count);
    }
}
