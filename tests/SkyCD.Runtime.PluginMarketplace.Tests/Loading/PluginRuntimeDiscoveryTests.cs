using System;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Factories;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Loading;

public sealed class PluginRuntimeDiscoveryTests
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
        var runtime = new PluginRuntime(host, TestRuntimeOptions.Options, layout,
            new PluginCatalogOptions { CatalogEndpoints = [endpoint] }, [manual]);
        var scanner = runtime.CreateAssemblyScanner(NullLogger<AssembliesListFactory>.Instance);

        try
        {
            var assembly = Assert.Single(scanner.BuildFromPaths());
            var plugin = Assert.IsType<Discovery.DiscoveredPlugin>(runtime.Discovery.ReadMetadata(assembly));
            Assert.Equal(Path.Combine(manual, "Slice.dll"), plugin.AssemblyLocation);
            Assert.True(runtime.IsCompatible(plugin));
            Assert.NotEmpty(runtime.Discovery.FindContributionTypes(assembly));
            Assert.Equal(host, runtime.CatalogOptions.HostVersion);
            Assert.Equal(endpoint, Assert.Single(runtime.CatalogOptions.CatalogEndpoints));
            var installer = runtime.CreateInstaller(NullLogger<PluginInstallService>.Instance);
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
