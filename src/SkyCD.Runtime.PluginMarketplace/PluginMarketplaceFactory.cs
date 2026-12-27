using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Transport;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>Creates marketplace instances using a preconfigured host profile, install layout and feeds.</summary>
public sealed class PluginMarketplaceFactory(
    NuGetVersion hostVersion,
    PluginRuntimeOptions profile,
    PluginInstallLayout installLayout,
    PluginCatalogOptions catalogOptions,
    IEnumerable<string>? discoveryRoots = null)
{
    private readonly PluginRuntimeOptions configuredProfile = profile with
    {
        ContractInterfaceFullNames = Array.AsReadOnly(profile.ContractInterfaceFullNames.ToArray()),
        SharedHostAssemblies = Array.AsReadOnly(profile.SharedHostAssemblies.ToArray())
    };

    private readonly PluginCatalogOptions configuredCatalog = catalogOptions with
    {
        HostVersion = hostVersion,
        CatalogEndpoints = Array.AsReadOnly(catalogOptions.CatalogEndpoints.ToArray()),
        RetiredCatalogEndpoints = Array.AsReadOnly(catalogOptions.RetiredCatalogEndpoints.ToArray())
    };

    private readonly IReadOnlyList<string> roots =
        Array.AsReadOnly((discoveryRoots ?? []).Append(installLayout.PluginRoot).Distinct().ToArray());

    public PluginMarketplaceInstance Create(ILoggerFactory? loggerFactory = null,
        Func<IPluginCatalogCache>? createCatalogCache = null,
        Func<IPluginInstallLifecycle>? createInstallLifecycle = null) =>
        new(hostVersion, configuredProfile, installLayout, configuredCatalog, roots,
            loggerFactory ?? NullLoggerFactory.Instance, createCatalogCache, createInstallLifecycle);
}
