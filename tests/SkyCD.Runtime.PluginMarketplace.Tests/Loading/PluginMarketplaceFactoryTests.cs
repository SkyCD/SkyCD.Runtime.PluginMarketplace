using System;
using System.IO;
using System.Collections.Generic;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Transport;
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
        var staging = Path.Combine(workspace.Root, "staging");
        var host = NuGetVersion.Parse("3.5.0-beta.2");
        var configuration = new FixtureConfiguration(host, installed, staging, manual, endpoint);
        var factory = new PluginMarketplaceFactory(configuration);
        using var marketplace = factory.Create();
        using var otherMarketplace = factory.Create();
        var scanner = marketplace.AssemblyScanner;
        Assert.Equal(0, configuration.CatalogCachesCreated);
        Assert.Equal(0, configuration.InstallLifecyclesCreated);

        try
        {
            var assembly = Assert.Single(scanner.BuildFromPaths());
            var plugin = Assert.IsType<Discovery.DiscoveredPlugin>(marketplace.Discovery.ReadMetadata(assembly));
            Assert.Equal(Path.Combine(manual, "Slice.dll"), plugin.AssemblyLocation);
            Assert.True(marketplace.IsCompatible(plugin));
            Assert.NotEmpty(marketplace.Discovery.FindContributionTypes(assembly));
            configuration.EntryTypeOverride = false;
            Assert.Empty(otherMarketplace.AssemblyScanner.BuildFromPaths());
            Assert.Equal(host, marketplace.Catalog.Options.HostVersion);
            Assert.Equal(endpoint, Assert.Single(marketplace.Catalog.Options.CatalogEndpoints));
            var package = new MarketplacePackage { PackageId = plugin.Id, SourceUri = endpoint };
            Assert.Equal(new Uri(endpoint, "icon.png"), marketplace.Catalog.Options.FallbackArtworkResolver!(package));
            var installer = marketplace.Installer;
            Assert.Same(installer, marketplace.Installer);
            Assert.Same(marketplace.Catalog, marketplace.Catalog);
            Assert.NotSame(marketplace.Catalog, otherMarketplace.Catalog);
            marketplace.Catalog.SetRepositorySources([new Uri("https://custom.example/plugins.json")]);
            Assert.Empty(otherMarketplace.Catalog.RepositorySources);
            Assert.Equal(2, configuration.CatalogCachesCreated);
            Assert.Equal(1, configuration.InstallLifecyclesCreated);
            Assert.Equal(installed, marketplace.InstallRoot);
            Assert.Equal(staging, marketplace.StagingRoot);
            Assert.Equal(installed, installer.Layout.PluginRoot);
            Assert.Equal(staging, installer.Layout.StagingRoot);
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

    private sealed class FixtureConfiguration(NuGetVersion hostVersion, string installRoot, string stagingRoot,
        string manualRoot, Uri endpoint) : IMarketplacePluginConfiguration
    {
        public NuGetVersion HostVersion => hostVersion;
        public string InstallRoot => installRoot;
        public string StagingRoot => stagingRoot;
        public IReadOnlyList<string> DiscoveryRoots => [manualRoot];
        public IReadOnlyList<Uri> CatalogEndpoints => [endpoint];
        public IReadOnlyList<Type> ContractInterfaces => TestMarketplaceConfiguration.Default.ContractInterfaces;
        public IReadOnlyCollection<string> SharedHostAssemblies => TestMarketplaceConfiguration.Default.SharedHostAssemblies;
        public string PluginIdAttributeFullName => TestMarketplaceConfiguration.Default.PluginIdAttributeFullName;
        public string MinHostVersionAttributeFullName => TestMarketplaceConfiguration.Default.MinHostVersionAttributeFullName;
        public string MaxHostVersionAttributeFullName => TestMarketplaceConfiguration.Default.MaxHostVersionAttributeFullName;

        public bool? EntryTypeOverride { get; set; }
        public bool? IsEntryType(Type type) => EntryTypeOverride;
        public Uri ResolveFallbackArtwork(MarketplacePackage package) => new(package.SourceUri, "icon.png");

        public int CatalogCachesCreated { get; private set; }
        public int InstallLifecyclesCreated { get; private set; }

        public IPluginCatalogCache CreateCatalogCache()
        {
            CatalogCachesCreated++;
            return new InMemoryPluginCatalogCache();
        }

        public IPluginInstallLifecycle? CreateInstallLifecycle()
        {
            InstallLifecyclesCreated++;
            return null;
        }
    }
}
