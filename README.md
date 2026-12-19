# SkyCD.Runtime.PluginMarketplace

`SkyCD.Runtime.PluginMarketplace` provides the marketplace catalog, plugin installation and plugin runtime pieces of a plugin-enabled .NET application. The hosting application keeps its own plugin contracts and SDK types; the library works from the profile and adapters the host supplies.

## What it covers

- Publisher manifest and NuGet v3 feed resolution, including last-known-good caching and compatibility reports.
- Staged package install, update and uninstall with pending markers, receipts, rollback and crash recovery on the next start.
- Metadata-only entry scanning, collectible per-folder load contexts and activation reconciliation.

## Host configuration

Describe the host's SDK types by metadata name so the library never references host assemblies:

```csharp
using SkyCD.Runtime.PluginMarketplace;

var runtimeOptions = new PluginRuntimeOptions
{
    ContractInterfaceFullNames = ["MyApp.Sdk.IPluginCapability"],
    PluginIdAttributeFullName = "MyApp.Sdk.PluginIdAttribute",
    MinHostVersionAttributeFullName = "MyApp.Sdk.MinHostVersionAttribute",
    MaxHostVersionAttributeFullName = "MyApp.Sdk.MaxHostVersionAttribute",
    SharedHostAssemblies = ["MyApp.Sdk", "MyApp.Shared"],
    DefaultMinHostVersion = new Version(1, 0, 0)
};
```

## Marketplace catalog

```csharp
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Services;

var options = new PluginCatalogOptions
{
    CatalogEndpoints = [new Uri("https://publisher.example/plugins.json")],
    HostVersion = new Version(1, 4, 0),
    RuntimeIdentifier = "linux-x64"
};

using var catalog = new PluginCatalog(options);
var result = await catalog.GetCatalogAsync();
```

`PluginCatalogOptions.FallbackArtworkResolver` lets the host resolve an icon address for packages whose publisher manifest carries no relative icon path.

## Install and update

```csharp
using Microsoft.Extensions.Logging.Abstractions;
using SkyCD.Runtime.PluginMarketplace.Installation;

var layout = new PluginInstallLayout(pluginRoot, stagingRoot);
var installer = new PluginInstallService(layout, hostVersion, NullLogger<PluginInstallService>.Instance,
    runtimeOptions: runtimeOptions);

await installer.StageInstallAsync(new PluginPackageRequest(feedUrl, packageId, version));
// On the next start, before plugin discovery:
await installer.ApplyPendingAsync();
```

## Discovery, loading and activation

```csharp
using SkyCD.Runtime.PluginMarketplace.Activation;

var loadContext = new PluginLoadContext(pluginDirectory, runtimeOptions.SharedHostAssemblies);
var entry = loadContext.LoadEntry(entryPath);

var activation = new PluginActivationService(activationAdapter);
await activation.ApplyAsync([new PluginCapabilitySet(pluginId, capabilities)]);
```

The host implements `IPluginActivationAdapter` to map its own capability types onto start and stop calls.

## Build

```sh
dotnet restore SkyCD.Runtime.PluginMarketplace.slnx --locked-mode
dotnet test SkyCD.Runtime.PluginMarketplace.slnx -c Release --no-restore
dotnet pack src/SkyCD.Runtime.PluginMarketplace -c Release --no-build -o artifacts
```

Extracted from [SkyCD](https://github.com/SkyCD/SkyCD/tree/main/src/SkyCD.Plugin.Runtime). Licensed under BSD 2-Clause.
