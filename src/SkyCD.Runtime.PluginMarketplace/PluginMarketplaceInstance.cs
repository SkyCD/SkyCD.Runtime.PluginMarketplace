using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Discovery;
using SkyCD.Runtime.PluginMarketplace.Factories;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Services;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Transport;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>A configured marketplace with a reusable catalog, installer and discovery services.</summary>
public sealed class PluginMarketplaceInstance : IDisposable
{
    private readonly IMarketplacePluginConfiguration profile;
    private readonly ILogger<PluginInstallService> installerLogger;
    private readonly Lazy<IPluginInstallLifecycle?> lifecycle;
    private readonly Lazy<PluginInstallService> installer;
    private readonly object catalogGate = new();
    private readonly Func<PluginCatalog> createCatalog;
    private PluginCatalog? catalog;
    private bool disposed;

    internal PluginMarketplaceInstance(NuGetVersion hostVersion, IMarketplacePluginConfiguration profile,
        PluginInstallLayout installLayout, PluginCatalogOptions catalogOptions, IReadOnlyList<string> discoveryRoots,
        ILoggerFactory loggerFactory, Func<IPluginCatalogCache> createCatalogCache,
        Func<IPluginInstallLifecycle?> createInstallLifecycle)
    {
        HostVersion = hostVersion;
        InstallRoot = installLayout.PluginRoot;
        StagingRoot = installLayout.StagingRoot;
        this.profile = profile;
        installerLogger = loggerFactory.CreateLogger<PluginInstallService>();
        lifecycle = new Lazy<IPluginInstallLifecycle?>(createInstallLifecycle);
        installer = new Lazy<PluginInstallService>(() => CreateInstaller(InstallRoot, StagingRoot));
        Discovery = new DiscoveredPluginFactory(profile);
        AssemblyScanner = new AssembliesListFactory(loggerFactory.CreateLogger<AssembliesListFactory>(),
            profile, HostVersion, discoveryRoots);
        createCatalog = () => new PluginCatalog(catalogOptions,
            createCatalogCache(),
            new PluginRepositorySourceStore(catalogOptions));
    }

    public NuGetVersion HostVersion { get; }

    public string InstallRoot { get; }

    public string StagingRoot { get; }

    public DiscoveredPluginFactory Discovery { get; }

    public AssembliesListFactory AssemblyScanner { get; }

    public PluginInstallService Installer => installer.Value;

    public PluginCatalog Catalog
    {
        get
        {
            lock (catalogGate)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                return catalog ??= createCatalog();
            }
        }
    }

    /// <summary>Creates an installer for a user-selected layout using this marketplace's host profile.</summary>
    public PluginInstallService CreateInstaller(string installRoot, string stagingRoot) =>
        new(new PluginInstallLayout(installRoot, stagingRoot), HostVersion, installerLogger,
            configuration: profile, lifecycle: lifecycle.Value);

    /// <summary>Routes install operations through the host's current ordered installation directories.</summary>
    public ConfiguredPluginInstaller CreateConfiguredInstaller(IPluginInstallRootSource roots)
    {
        ArgumentNullException.ThrowIfNull(roots);
        return new ConfiguredPluginInstaller(roots, this, installerLogger);
    }

    public bool IsCompatible(DiscoveredPlugin plugin) =>
        PluginCompatibilityEvaluator.IsCompatible(plugin.MinHostVersion, plugin.MaxHostVersion, HostVersion);

    public void Dispose()
    {
        lock (catalogGate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            catalog?.Dispose();
        }
    }
}
