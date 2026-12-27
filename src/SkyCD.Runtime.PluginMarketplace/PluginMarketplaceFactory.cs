using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Transport;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>Creates marketplace instances from a preconfigured host.</summary>
public sealed class PluginMarketplaceFactory
{
    private readonly PluginRuntimeOptions profile;
    private readonly PluginInstallLayout layout;
    private readonly PluginCatalogOptions catalog;
    private readonly IReadOnlyList<string> discoveryRoots;
    private readonly ILoggerFactory loggerFactory;
    private readonly Func<IPluginCatalogCache> createCatalogCache;
    private readonly Func<IPluginInstallLifecycle?> createInstallLifecycle;

    public PluginMarketplaceFactory(IMarketplacePluginConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var defaultProfile = new PluginRuntimeOptions
        {
            ContractInterfaces = Array.AsReadOnly(configuration.ContractInterfaces.ToArray()),
            SharedHostAssemblies = Array.AsReadOnly(configuration.SharedHostAssemblies.ToArray()),
            PluginIdAttributeFullName = configuration.PluginIdAttributeFullName,
            MinHostVersionAttributeFullName = configuration.MinHostVersionAttributeFullName,
            MaxHostVersionAttributeFullName = configuration.MaxHostVersionAttributeFullName,
            RequiredPluginAttributeFullName = configuration.RequiredPluginAttributeFullName,
            BuiltInPluginAssembly = configuration.BuiltInPluginAssembly,
            DefaultMinHostVersion = configuration.DefaultMinHostVersion
        };
        profile = defaultProfile with
        {
            EntryTypePredicate = type => configuration.IsEntryType(type) ?? defaultProfile.IsDefaultEntryType(type)
        };
        layout = new PluginInstallLayout(configuration.InstallRoot, configuration.StagingRoot);
        catalog = new PluginCatalogOptions
        {
            HostVersion = configuration.HostVersion,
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
}
