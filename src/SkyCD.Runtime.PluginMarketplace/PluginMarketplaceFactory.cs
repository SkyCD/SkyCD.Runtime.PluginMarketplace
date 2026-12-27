using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Transport;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>Creates marketplace instances from a preconfigured host.</summary>
public sealed class PluginMarketplaceFactory
{
    private readonly IMarketplacePluginConfiguration profile;
    private readonly PluginInstallLayout layout;
    private readonly PluginCatalogOptions catalog;
    private readonly IReadOnlyList<string> discoveryRoots;
    private readonly ILoggerFactory loggerFactory;
    private readonly Func<IPluginCatalogCache> createCatalogCache;
    private readonly Func<IPluginInstallLifecycle?> createInstallLifecycle;

    public PluginMarketplaceFactory(IMarketplacePluginConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        layout = new PluginInstallLayout(configuration.InstallRoot, configuration.StagingRoot);
        profile = new DiscoveryConfiguration(configuration, layout);
        catalog = new PluginCatalogOptions
        {
            HostVersion = profile.HostVersion,
            CatalogEndpoints = Array.AsReadOnly(configuration.CatalogEndpoints.ToArray()),
            RetiredCatalogEndpoints = Array.AsReadOnly(configuration.RetiredCatalogEndpoints.ToArray()),
            FallbackArtworkResolver = configuration.ResolveFallbackArtwork,
            RuntimeIdentifier = configuration.RuntimeIdentifier,
            IncludePrerelease = configuration.IncludePrerelease,
            MaxCatalogBytes = configuration.MaxCatalogBytes,
            MaxManifestBytes = configuration.MaxManifestBytes,
            MaxFeedDocumentBytes = configuration.MaxFeedDocumentBytes,
            MaxSourceConcurrency = configuration.MaxSourceConcurrency,
            MaxPackagesPerManifest = configuration.MaxPackagesPerManifest,
            MaxReleasesPerPackage = configuration.MaxReleasesPerPackage,
            CacheLifetime = configuration.CacheLifetime,
            RequestTimeout = configuration.RequestTimeout
        };
        discoveryRoots = Array.AsReadOnly(configuration.DiscoveryRoots.Append(layout.PluginRoot).Distinct().ToArray());
        loggerFactory = configuration.LoggerFactory ?? NullLoggerFactory.Instance;
        createCatalogCache = configuration.CreateCatalogCache;
        createInstallLifecycle = configuration.CreateInstallLifecycle;
    }

    public PluginMarketplaceInstance Create() =>
        new(catalog.HostVersion, profile, layout, catalog, discoveryRoots, loggerFactory,
            createCatalogCache, createInstallLifecycle);

    private sealed class DiscoveryConfiguration(IMarketplacePluginConfiguration source, PluginInstallLayout layout)
        : IMarketplacePluginConfiguration
    {
        public NuGetVersion HostVersion { get; } = source.HostVersion;
        public string InstallRoot => layout.PluginRoot;
        public string StagingRoot => layout.StagingRoot;
        public IReadOnlyList<Type> ContractInterfaces { get; } = Array.AsReadOnly(source.ContractInterfaces.ToArray());
        public IReadOnlyCollection<string> SharedHostAssemblies { get; } =
            Array.AsReadOnly(source.SharedHostAssemblies.ToArray());
        public string PluginIdAttributeFullName { get; } = source.PluginIdAttributeFullName;
        public string MinHostVersionAttributeFullName { get; } = source.MinHostVersionAttributeFullName;
        public string MaxHostVersionAttributeFullName { get; } = source.MaxHostVersionAttributeFullName;
        public string RequiredPluginAttributeFullName { get; } = source.RequiredPluginAttributeFullName;
        public Assembly? BuiltInPluginAssembly { get; } = source.BuiltInPluginAssembly;
        public NuGetVersion DefaultMinHostVersion { get; } = source.DefaultMinHostVersion;

        public bool? IsEntryType(Type type) => source.IsEntryType(type);
    }
}
