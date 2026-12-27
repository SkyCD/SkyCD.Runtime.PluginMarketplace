# SkyCD.Runtime.PluginMarketplace

`SkyCD.Runtime.PluginMarketplace` provides the marketplace catalog, plugin installation and plugin runtime pieces of a plugin-enabled .NET application. The hosting application keeps its own plugin contracts and SDK types; the library works from the profile and adapters the host supplies.

## What it covers

- Publisher manifest and NuGet v3 feed resolution, including last-known-good caching and compatibility reports.
- Staged package install, update and uninstall with pending markers, receipts, rollback and crash recovery on the next start.
- Metadata-only entry scanning, collectible per-folder load contexts and activation reconciliation.

## Host configuration

Describe the host's SDK types by metadata name so the library never references host assemblies:

```csharp
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;

var runtimeOptions = new PluginRuntimeOptions
{
    ContractInterfaceFullNames = ["MyApp.Sdk.IPluginCapability"],
    PluginIdAttributeFullName = "MyApp.Sdk.PluginIdAttribute",
    MinHostVersionAttributeFullName = "MyApp.Sdk.MinHostVersionAttribute",
    MaxHostVersionAttributeFullName = "MyApp.Sdk.MaxHostVersionAttribute",
    SharedHostAssemblies = ["MyApp.Sdk", "MyApp.Shared"],
    DefaultMinHostVersion = NuGetVersion.Parse("1.0.0")
};
var runtime = new PluginRuntime(
    NuGetVersion.Parse("1.4.0"),
    runtimeOptions,
    new PluginInstallLayout(pluginRoot, stagingRoot),
    new PluginCatalogOptions
    {
        CatalogEndpoints = [new Uri("https://publisher.example/plugins.json")]
    },
    discoveryRoots: [manualPluginRoot]);
```

## Marketplace catalog

```csharp
using SkyCD.Runtime.PluginMarketplace.Marketplace.Services;

using var catalog = new PluginCatalog(runtime.CatalogOptions);
var result = await catalog.GetCatalogAsync();
```

`PluginCatalogOptions.FallbackArtworkResolver` lets the host resolve an icon address for packages whose publisher manifest carries no relative icon path.

## Install and update

```csharp
using Microsoft.Extensions.Logging.Abstractions;
using SkyCD.Runtime.PluginMarketplace.Installation;

var installer = runtime.CreateInstaller(NullLogger<PluginInstallService>.Instance);

await installer.StageInstallAsync(new PluginPackageRequest(feedUrl, packageId, version));
// On the next start, before plugin discovery:
await installer.ApplyPendingAsync();
```

## Discovery, loading and activation

```csharp
using SkyCD.Runtime.PluginMarketplace.Factories;

var scanner = runtime.CreateAssemblyScanner(NullLogger<AssembliesListFactory>.Instance);
foreach (var assembly in scanner.BuildFromPaths())
{
    if (runtime.Discovery.ReadMetadata(assembly) is { } plugin && runtime.IsCompatible(plugin))
    {
        var contributionTypes = runtime.Discovery.FindContributionTypes(assembly);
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
