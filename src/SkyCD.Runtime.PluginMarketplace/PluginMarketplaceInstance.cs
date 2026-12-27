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
    private readonly PluginRuntimeOptions profile;
    private readonly ILogger<PluginInstallService> installerLogger;
    private readonly Lazy<IPluginInstallLifecycle?> lifecycle;
    private readonly Lazy<PluginInstallService> installer;
    private readonly object catalogGate = new();
    private readonly Func<PluginCatalog> createCatalog;
    private PluginCatalog? catalog;
    private bool disposed;

    internal PluginMarketplaceInstance(NuGetVersion hostVersion, PluginRuntimeOptions profile,
        PluginInstallLayout installLayout, PluginCatalogOptions catalogOptions, IReadOnlyList<string> discoveryRoots,
        ILoggerFactory loggerFactory, Func<IPluginCatalogCache>? createCatalogCache,
        Func<IPluginInstallLifecycle>? createInstallLifecycle)
    {
        HostVersion = hostVersion;
        InstallLayout = installLayout;
        this.profile = profile;
        installerLogger = loggerFactory.CreateLogger<PluginInstallService>();
        lifecycle = new Lazy<IPluginInstallLifecycle?>(() => createInstallLifecycle?.Invoke());
        installer = new Lazy<PluginInstallService>(() => CreateInstaller(InstallLayout));
        Discovery = new DiscoveredPluginFactory(profile);
        AssemblyScanner = new AssembliesListFactory(loggerFactory.CreateLogger<AssembliesListFactory>(),
            profile, HostVersion, discoveryRoots);
        createCatalog = () => new PluginCatalog(catalogOptions,
            createCatalogCache?.Invoke() ?? new InMemoryPluginCatalogCache(),
            new PluginRepositorySourceStore(catalogOptions));
    }

    public NuGetVersion HostVersion { get; }

    public PluginInstallLayout InstallLayout { get; }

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
    public PluginInstallService CreateInstaller(PluginInstallLayout layout) =>
        new(layout, HostVersion, installerLogger, runtimeOptions: profile, lifecycle: lifecycle.Value);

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
