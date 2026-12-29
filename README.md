# SkyCD.Runtime.PluginMarketplace

`SkyCD.Runtime.PluginMarketplace` provides the marketplace catalog, plugin installation and plugin runtime pieces of a plugin-enabled .NET application. The hosting application keeps its own plugin contracts and SDK types; the library works from the profile and adapters the host supplies.

## Installation

```sh
dotnet add package SkyCD.Runtime.PluginMarketplace --version 0.1.0
```

[View the package on NuGet.org](https://www.nuget.org/packages/SkyCD.Runtime.PluginMarketplace).

## What it covers

- Publisher manifest and NuGet v3 feed resolution, including last-known-good caching and compatibility reports.
- Staged package install, update and uninstall with pending markers, receipts, rollback and crash recovery on the next start.
- Metadata-only entry scanning, collectible per-folder load contexts and activation reconciliation.

## Host configuration

Implement one configuration for the host version, directories, SDK contracts and catalog feeds. The cache and install lifecycle hooks are optional. The defaults use an in-memory cache and no lifecycle adapter. Use the optional `IsEntryType(Type)` and `ResolveFallbackArtwork(MarketplacePackage)` methods to customize discovery and artwork.

```csharp
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace;

// At startup, create and retain one marketplace instance:
var factory = new PluginMarketplaceFactory(new MyMarketplaceConfiguration(pluginRoot, stagingRoot));
using var marketplace = factory.Create();
```

```csharp
sealed class MyMarketplaceConfiguration(string installRoot, string stagingRoot) : IMarketplacePluginConfiguration
{
    public NuGetVersion HostVersion => NuGetVersion.Parse("1.4.0");
    public string InstallRoot => installRoot;
    public string StagingRoot => stagingRoot;
    public IReadOnlyList<Type> ContractInterfaces => [typeof(MyApp.Sdk.IPluginCapability)];
    public IReadOnlyCollection<string> SharedHostAssemblies => ["MyApp.Sdk"];
    public string PluginIdAttributeFullName => "MyApp.Sdk.PluginIdAttribute";
    public string MinHostVersionAttributeFullName => "MyApp.Sdk.MinHostVersionAttribute";
    public IReadOnlyList<Uri> CatalogEndpoints => [new Uri("https://publisher.example/plugins.json")];
}
```

## Marketplace events

Subscribe on the marketplace instance before running an operation:

```csharp
marketplace.InstallDestinationUnavailable += (_, data) =>
    hostNotifications.InstallDestinationUnavailable(data.PackageId, data.InstallRoot, data.Exception);
marketplace.DiscoveryRootMissing += (_, data) =>
    hostNotifications.DiscoveryRootMissing(data.DirectoryPath);
```

Each event provides typed fields so the host can choose its own display text or logging policy. Operations return their usual results. Handlers run synchronously on the operation's thread, and an exception in one handler does not interrupt the operation or the other handlers.

## Marketplace catalog

```csharp
var result = await marketplace.Catalog.GetCatalogAsync();
```

`PluginCatalogOptions.FallbackArtworkResolver` lets the host resolve an icon address for packages whose publisher manifest carries no relative icon path.

## Install and update

```csharp
var installer = marketplace.Installer;

await installer.StageInstallAsync(new PluginPackageRequest(feedUrl, packageId, version));
// On the next start, before plugin discovery:
await installer.ApplyPendingAsync();
```

For hosts with user-selectable install folders, implement `IPluginInstallRootSource` and call `marketplace.CreateConfiguredInstaller(rootSource)` once. The installer reads the current folder order for each operation. Updates, uninstalls, and pending operations stay with the root that owns the package.

## Discovery, loading and activation

```csharp
var scanner = marketplace.AssemblyScanner;
foreach (var assembly in scanner.BuildFromPaths())
{
    if (marketplace.Discovery.ReadMetadata(assembly) is { } plugin && marketplace.IsCompatible(plugin))
    {
        var contributionTypes = marketplace.Discovery.FindContributionTypes(assembly);
        // Activate these types using the host SDK and the host's service resolver.
    }
}
```

Discovery scans the install root and any additional discovery roots, including manually copied DLLs with no package receipt. Installer operations still use receipts to establish marketplace ownership. The host owns the returned load contexts and unloads them after deactivating the associated capabilities. The host implements `IPluginActivationAdapter` to map its capability types onto start and stop calls.

## Storage and list persistence

Plugin payloads and staging content stay on disk under `PluginInstallLayout`; the lists around them can live in the host's own storage, such as a database:

- **Installed packages**: pass an `IPluginInstallMetadataStore` as `metadataStore:` to `PluginInstallService`. The default `FilePluginInstallMetadataStore` writes `.plugin-install.json` receipts inside install folders and pending markers in staging. A custom store keeps receipts and pending operations in the host database and can ignore the supplied folder path.
- **User repository sources**: pass an `IPluginRepositorySourceStore` to `PluginCatalog`. The default `PluginRepositorySourceStore` keeps the list in memory; a custom store persists it. Use `PluginRepositorySourceStore.Normalize(options, uris)` to apply the accepted HTTPS and built-in endpoint rules.
- **Marketplace available packages**: `PluginCatalog` takes an `IPluginCatalogCache` for the resolved catalog and manifest snapshots; the default `InMemoryPluginCatalogCache` keeps them in memory.
- **Enabled plugins**: activation state is owned by the host. Pass the enabled `PluginCapabilitySet` list to `PluginActivationService`; the library does not store it.

## Build

```sh
dotnet restore SkyCD.Runtime.PluginMarketplace.slnx --locked-mode
dotnet test SkyCD.Runtime.PluginMarketplace.slnx -c Release --no-restore
dotnet pack src/SkyCD.Runtime.PluginMarketplace -c Release --no-build -o artifacts
```

Extracted from [SkyCD](https://github.com/SkyCD/SkyCD/tree/main/src/SkyCD.Plugin.Runtime). Licensed under BSD 2-Clause.
