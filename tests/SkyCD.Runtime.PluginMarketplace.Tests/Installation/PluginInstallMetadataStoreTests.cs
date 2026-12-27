using NuGet.Versioning;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Tests;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Installation;

/// <summary>
/// Proves a host can keep the installed list (receipts and pending operations) in its own store such as a
/// database while plugin payloads and staging stay on disk.
/// </summary>
public sealed class PluginInstallMetadataStoreTests : IDisposable
{
    private const string PluginId = "skycd.plugin.slip-slice";

    private static readonly NuGetVersion HostVersion = new(3, 5, 0);

    private readonly TestWorkspace workspace = new();

    private readonly PluginPackageFixtures fixtures = new();

    private string root => workspace.Root;

    public void Dispose()
    {
        workspace.Dispose();
    }

    [Fact]
    public async Task CustomStore_KeepsReceiptsAndPendingOperationsOutOfTheInstallFolders()
    {
        var feed = new FakeNuGetFeed();
        var metadata = new InMemoryInstallMetadataStore();
        var service = CreateService(feed, metadata);
        var installFolder = service.Layout.ResolveInstallFolder(PluginId);

        feed.AddPackage(PluginId, "1.0.0", Package("1.0.0"));
        var staged = await service.StageInstallAsync(Request("1.0.0"));

        Assert.True(staged.IsSuccess, staged.Message);
        Assert.NotNull(metadata.TryReadPending(PluginId));
        Assert.Empty(PendingMarkerFiles(service));

        var applied = Assert.Single(await CreateService(feed, metadata).ApplyPendingAsync());

        Assert.True(applied.IsSuccess, applied.Message);
        Assert.Equal("1.0.0", metadata.ReadReceipt(PluginId, installFolder).Version);
        Assert.False(File.Exists(Path.Combine(installFolder, PluginInstallLayout.ReceiptFileName)));
        Assert.Null(metadata.TryReadPending(PluginId));

        feed.AddPackage(PluginId, "2.0.0", Package("2.0.0"));
        Assert.True((await service.StageInstallAsync(Request("2.0.0"))).IsSuccess);
        var updated = Assert.Single(await CreateService(feed, metadata).ApplyPendingAsync());

        Assert.True(updated.IsSuccess, updated.Message);
        Assert.Equal("2.0.0", updated.State.ActiveVersion);
        var receipt = metadata.ReadReceipt(PluginId, installFolder);
        Assert.Equal("2.0.0", receipt.Version);
        Assert.Equal("1.0.0", receipt.PreviousVersion);
        Assert.False(File.Exists(Path.Combine(installFolder, PluginInstallLayout.ReceiptFileName)));
        Assert.Equal("2.0.0",
            File.ReadAllText(Path.Combine(installFolder, "lib", PluginPackageFixtures.DefaultTargetFramework,
                "package-version.txt")));

        var uninstalled = await CreateService(feed, metadata).UninstallAsync(PluginId);

        Assert.True(uninstalled.IsSuccess, uninstalled.Message);
        Assert.Empty(metadata.ReadReceipts());
        Assert.Null(metadata.TryReadPending(PluginId));
        Assert.False(Directory.Exists(installFolder));
    }

    [Fact]
    public async Task CustomStore_RecoversAnUpdateInterruptedAfterContentMove()
    {
        var feed = new FakeNuGetFeed();
        var metadata = new InMemoryInstallMetadataStore();
        var service = CreateService(feed, metadata);
        feed.AddPackage(PluginId, "1.0.0", Package("1.0.0"));
        Assert.True((await service.StageInstallAsync(Request("1.0.0"))).IsSuccess);
        Assert.True(Assert.Single(await service.ApplyPendingAsync()).IsSuccess);

        feed.AddPackage(PluginId, "2.0.0", Package("2.0.0"));
        Assert.True((await service.StageInstallAsync(Request("2.0.0"))).IsSuccess);
        var pending = metadata.TryReadPending(PluginId)!;
        var installFolder = service.Layout.ResolveInstallFolder(PluginId);
        var backupFolder = Path.Combine(service.Layout.PluginRoot, $".backup-{PluginId}-{Guid.NewGuid():N}");
        Directory.Move(installFolder, backupFolder);
        Directory.Move(Path.Combine(pending.StagedPath!, "prepared"), installFolder);

        // The stored receipt still names 1.0.0 because the crash happened before the new receipt was written.
        Assert.Equal("1.0.0", metadata.ReadReceipt(PluginId, installFolder).Version);

        var applied = Assert.Single(await CreateService(feed, metadata).ApplyPendingAsync());

        Assert.True(applied.IsSuccess, applied.Message);
        Assert.Equal("2.0.0", applied.State.ActiveVersion);
        Assert.Equal("2.0.0", metadata.ReadReceipt(PluginId, installFolder).Version);
        Assert.Null(metadata.TryReadPending(PluginId));
        Assert.Equal("2.0.0",
            File.ReadAllText(Path.Combine(installFolder, "lib", PluginPackageFixtures.DefaultTargetFramework,
                "package-version.txt")));
    }

    private PluginInstallService CreateService(FakeNuGetFeed feed, IPluginInstallMetadataStore metadata) => new(
        new PluginInstallLayout(Path.Combine(root, "plugins"), Path.Combine(root, "staging", HostVersion.ToString())),
        HostVersion,
        new TestLogger<PluginInstallService>(),
        feed,
        configuration: TestMarketplaceConfiguration.Default,
        metadataStore: metadata);

    private static PluginPackageRequest Request(string version) =>
        new(FakeNuGetFeed.ServiceIndexUrl, PluginId, version);

    private byte[] Package(string version) =>
        fixtures.Build(fixtures.CreateFreshPlugin(PluginId, version));

    private static List<string> PendingMarkerFiles(PluginInstallService service)
    {
        var directory = Path.Combine(service.Layout.StagingRoot, "pending");
        return Directory.Exists(directory) ? Directory.GetFiles(directory).ToList() : [];
    }

    private sealed class InMemoryInstallMetadataStore : IPluginInstallMetadataStore
    {
        private readonly Dictionary<string, PluginInstallReceipt> receipts = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, PluginInstallOperation> pending = new(StringComparer.OrdinalIgnoreCase);

        public bool HasReceipt(string pluginId, string installFolder) => receipts.ContainsKey(pluginId);

        public PluginInstallReceipt? TryReadReceipt(string pluginId, string installFolder) =>
            receipts.GetValueOrDefault(pluginId);

        public PluginInstallReceipt ReadReceipt(string pluginId, string installFolder) =>
            receipts.TryGetValue(pluginId, out var receipt)
                ? receipt
                : throw new KeyNotFoundException($"No receipt for {pluginId}.");

        public void WriteReceipt(string pluginId, string installFolder, PluginInstallReceipt receipt) =>
            receipts[pluginId] = receipt;

        public void DeleteReceipt(string pluginId, string installFolder) => receipts.Remove(pluginId);

        public IReadOnlyDictionary<string, PluginInstallReceipt> ReadReceipts() =>
            new Dictionary<string, PluginInstallReceipt>(receipts, StringComparer.OrdinalIgnoreCase);

        public PluginInstallOperation? TryReadPending(string pluginId) => pending.GetValueOrDefault(pluginId);

        public void WritePending(PluginInstallOperation operation) => pending[operation.PluginId] = operation;

        public void DeletePending(string pluginId) => pending.Remove(pluginId);

        public IReadOnlyList<string> ListPendingPluginIds() =>
            pending.Keys.OrderBy(static id => id, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
