using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Discovery;
using SkyCD.Runtime.PluginMarketplace.Factories;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>Startup configuration shared by plugin discovery, the catalog and package installation.</summary>
public sealed class PluginRuntime(
    NuGetVersion hostVersion,
    PluginRuntimeOptions profile,
    PluginInstallLayout installLayout,
    PluginCatalogOptions catalogOptions,
    IEnumerable<string>? discoveryRoots = null)
{
    public NuGetVersion HostVersion { get; } = hostVersion;

    public PluginInstallLayout InstallLayout { get; } = installLayout;

    public PluginCatalogOptions CatalogOptions { get; } = catalogOptions with { HostVersion = hostVersion };

    public IReadOnlyList<string> DiscoveryRoots { get; } =
        (discoveryRoots ?? []).Append(installLayout.PluginRoot).Distinct().ToArray();

    public DiscoveredPluginFactory Discovery { get; } = new(profile);

    public AssembliesListFactory CreateAssemblyScanner(ILogger<AssembliesListFactory> logger) =>
        new(logger, profile, HostVersion, DiscoveryRoots);

    public PluginInstallService CreateInstaller(ILogger<PluginInstallService> logger,
        IPluginInstallLifecycle? lifecycle = null, PluginInstallLayout? layout = null) =>
        new(layout ?? InstallLayout, HostVersion, logger, runtimeOptions: profile, lifecycle: lifecycle);

    public bool IsCompatible(DiscoveredPlugin plugin) =>
        PluginCompatibilityEvaluator.IsCompatible(plugin.MinHostVersion, plugin.MaxHostVersion, HostVersion);
}
