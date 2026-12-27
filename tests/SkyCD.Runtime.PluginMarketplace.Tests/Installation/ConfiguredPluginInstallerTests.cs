using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Installation;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Installation;

public sealed class ConfiguredPluginInstallerTests
{
    [Fact]
    public async Task InstallOwnershipAndPendingOperationsFollowOriginalRootAfterReordering()
    {
        using var workspace = new TestWorkspace();
        var legacy = workspace.CreateDirectory("marketplace");
        var first = workspace.CreateDirectory("first");
        var second = Path.Combine(workspace.Root, "second");
        var configuration = TestMarketplaceConfiguration.Default with
        {
            InstallRoot = legacy,
            StagingRoot = workspace.CreateDirectory("staging")
        };
        using var marketplace = new PluginMarketplaceFactory(configuration).Create();
        var source = new TestRootSource(first) { ConfiguredRoots = [first, second] };
        var installer = marketplace.CreateConfiguredInstaller(source);

        const string pluginId = "fixture.plugin";
        const string packageId = "fixture.package";
        const string sourceUrl = "https://publisher.example/v3/index.json";
        var layout = new PluginInstallLayout(first, source.GetStagingRoot(first, configuration.HostVersion));
        var installFolder = Directory.CreateDirectory(layout.ResolveInstallFolder(pluginId)).FullName;
        WriteJson(layout.ResolveReceiptPath(installFolder), new PluginInstallReceipt
        {
            PluginId = pluginId,
            PackageId = packageId,
            Version = "1.0.0",
            SourceUrl = sourceUrl,
            EntryAssemblyPath = "Slice.dll",
            EntryAssemblyName = "Slice",
            AssemblyVersion = "1.0.0.0",
            InstalledAt = DateTimeOffset.UnixEpoch
        });
        var pendingPath = layout.ResolvePendingPath(pluginId);
        WriteJson(pendingPath, new PluginInstallOperation
        {
            PluginId = pluginId,
            PackageId = packageId,
            Version = "1.0.0",
            SourceUrl = sourceUrl,
            Status = PluginInstallOperationStatus.PendingRestart,
            EntryAssemblyPath = "Slice.dll",
            StagedAt = DateTimeOffset.UnixEpoch,
            ClaimedPluginIds = [pluginId]
        });

        source.ConfiguredRoots = [second, first, Path.Combine(first, ".")];

        Assert.Equal([second, first, legacy], installer.GetPluginRoots());
        Assert.Equal(PluginInstallOperationStatus.PendingRestart, installer.GetInstallState(pluginId).Status);
        Assert.True(Assert.Single(await installer.ApplyPendingAsync()).IsSuccess);
        Assert.False(File.Exists(pendingPath));
        Assert.False(Directory.Exists(second));
        Assert.True((await installer.UninstallAsync(pluginId)).IsSuccess);
        Assert.False(Directory.Exists(installFolder));
    }

    [Fact]
    public async Task MarketplacePublishesStructuredEventsWithoutChangingOperationResults()
    {
        using var workspace = new TestWorkspace();
        var installRoot = workspace.CreateDirectory("installed");
        var missingRoot = Path.Combine(workspace.Root, "missing");
        var configuration = TestMarketplaceConfiguration.Default with
        {
            InstallRoot = installRoot,
            StagingRoot = workspace.CreateDirectory("staging"),
        };
        using var marketplace = new PluginMarketplaceFactory(configuration).Create();
        var rootSource = new TestRootSource(installRoot)
        {
            ConfiguredRoots = [Path.GetPathRoot(installRoot)!]
        };
        var installer = marketplace.CreateConfiguredInstaller(rootSource);

        var missingRoots = new List<DiscoveryRootEvent>();
        var destinations = new List<InstallDestinationUnavailableEvent>();
        marketplace.DiscoveryRootMissing += (_, data) => missingRoots.Add(data);
        marketplace.InstallDestinationUnavailable += (_, _) => throw new InvalidOperationException("Observer failed.");
        marketplace.InstallDestinationUnavailable += (_, data) => destinations.Add(data);

        Assert.Empty(marketplace.AssemblyScanner.BuildFromPaths([missingRoot]));
        var failed = await installer.StageInstallAsync(new PluginPackageRequest(
            "https://publisher.example/v3/index.json", "Fixture.Package", "1.0.0"));

        Assert.Equal(missingRoot, Assert.Single(missingRoots).DirectoryPath);
        var destination = Assert.Single(destinations);
        Assert.Equal("Fixture.Package", destination.PackageId);
        Assert.Equal(Path.GetPathRoot(installRoot), destination.InstallRoot);
        Assert.IsType<ArgumentException>(destination.Exception);
        Assert.Equal(PluginInstallFailureReason.DestinationUnavailable, failed.FailureReason);
    }

    private static void WriteJson<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    private sealed class TestRootSource(string defaultRoot) : IPluginInstallRootSource
    {
        public string DefaultInstallRoot => defaultRoot;

        public IReadOnlyList<string> ConfiguredRoots { get; set; } = [];

        public IReadOnlyList<string> GetConfiguredRoots() => ConfiguredRoots;

        public string GetStagingRoot(string installRoot, NuGetVersion hostVersion) =>
            Path.Combine(installRoot + "-staging", hostVersion.ToNormalizedString());
    }
}
