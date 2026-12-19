using System;
using System.Linq;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Services;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Marketplace;

/// <summary>Configured catalog and retired addresses stay out of the user repository list.</summary>
public sealed class PluginCatalogOptionsTests
{
    private static readonly Uri DefaultCatalog = new("https://catalog.example/plugins.json");
    private static readonly Uri RetiredCatalog = new("https://old.example/plugins.json");

    private static PluginCatalogOptions Options() => new()
    {
        CatalogEndpoints = [DefaultCatalog],
        RetiredCatalogEndpoints = [RetiredCatalog]
    };

    [Fact]
    public void CatalogEndpoints_AreEmptyByDefault()
    {
        var options = new PluginCatalogOptions();

        Assert.Empty(options.CatalogEndpoints);
        Assert.Empty(options.RetiredCatalogEndpoints);
        Assert.Null(options.FallbackArtworkResolver);
    }

    [Fact]
    public void RetiredCatalogEndpoint_IsRecognizedAsBuiltIn()
    {
        var options = Options();

        Assert.True(options.IsBuiltInCatalogEndpoint(DefaultCatalog));
        Assert.True(options.IsBuiltInCatalogEndpoint(RetiredCatalog));
    }

    [Theory]
    [InlineData("HTTPS://Catalog.example/plugins.json")]
    [InlineData("https://OLD.example/plugins.json")]
    public void IsBuiltInCatalogEndpoint_IgnoresCase(string url)
    {
        Assert.True(Options().IsBuiltInCatalogEndpoint(new Uri(url)));
    }

    [Theory]
    [InlineData("https://repo.example/plugins.json")]
    [InlineData("https://catalog.example/other.json")]
    [InlineData("https://old.example/manifest.json")]
    public void IsBuiltInCatalogEndpoint_AcceptsPublisherManifests(string url)
    {
        Assert.False(Options().IsBuiltInCatalogEndpoint(new Uri(url)));
    }

    [Fact]
    public void RepositoryStore_DropsBuiltInCatalogAddressesAndKeepsUserEntries()
    {
        var store = new PluginRepositorySourceStore(Options());

        Assert.True(store.SetSources([
            RetiredCatalog,
            DefaultCatalog,
            new Uri("https://repo.example/plugins.json")
        ]));

        Assert.Equal(["https://repo.example/plugins.json"],
            store.Sources.Select(static source => source.AbsoluteUri));
    }
}
