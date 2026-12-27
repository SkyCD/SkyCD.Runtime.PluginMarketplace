using System;
using System.IO;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Loading;

public sealed class PluginMarketplaceFactoryTests
{
    [Fact]
    public void RuntimeDiscoversManualPluginsWithoutAReceipt()
    {
        using var workspace = new TestWorkspace();
        var manual = Directory.CreateDirectory(Path.Combine(workspace.Root, "manual")).FullName;
        var installed = Directory.CreateDirectory(Path.Combine(workspace.Root, "installed")).FullName;
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Slice.dll"), Path.Combine(manual, "Slice.dll"));
        var endpoint = new Uri("https://publisher.example/catalog.json");
        var layout = new PluginInstallLayout(installed, Path.Combine(workspace.Root, "staging"));
        var host = NuGetVersion.Parse("3.5.0-beta.2");
        var factory = new PluginMarketplaceFactory(host, TestRuntimeOptions.Options, layout,
            new PluginCatalogOptions { CatalogEndpoints = [endpoint] }, [manual]);
        using var marketplace = factory.Create();
        using var otherMarketplace = factory.Create();
        var scanner = marketplace.AssemblyScanner;

        try
        {
            var assembly = Assert.Single(scanner.BuildFromPaths());
            var plugin = Assert.IsType<Discovery.DiscoveredPlugin>(marketplace.Discovery.ReadMetadata(assembly));
            Assert.Equal(Path.Combine(manual, "Slice.dll"), plugin.AssemblyLocation);
            Assert.True(marketplace.IsCompatible(plugin));
            Assert.NotEmpty(marketplace.Discovery.FindContributionTypes(assembly));
            Assert.Equal(host, marketplace.Catalog.Options.HostVersion);
            Assert.Equal(endpoint, Assert.Single(marketplace.Catalog.Options.CatalogEndpoints));
            var installer = marketplace.Installer;
            Assert.Same(installer, marketplace.Installer);
            Assert.Same(marketplace.Catalog, marketplace.Catalog);
            Assert.NotSame(marketplace.Catalog, otherMarketplace.Catalog);
            marketplace.Catalog.SetRepositorySources([new Uri("https://custom.example/plugins.json")]);
            Assert.Empty(otherMarketplace.Catalog.RepositorySources);
            Assert.Equal(layout, installer.Layout);
            Assert.Equal(host, installer.HostVersion);
        }
        finally
        {
            foreach (var context in scanner.LoadedContexts)
            {
                context.Unload();
            }
        }
    }
}
