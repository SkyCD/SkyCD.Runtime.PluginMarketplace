using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Extensions.Logging;
using NuGet.Versioning;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Transport;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>Host settings and service factories used to configure a marketplace instance.</summary>
public interface IMarketplacePluginConfiguration
{
    NuGetVersion HostVersion { get; }

    string InstallRoot { get; }

    string StagingRoot { get; }

    IReadOnlyList<string> DiscoveryRoots => [];

    IReadOnlyList<Type> ContractInterfaces => [];

    string PluginIdAttributeFullName => string.Empty;

    string MinHostVersionAttributeFullName => string.Empty;

    string MaxHostVersionAttributeFullName => string.Empty;

    string RequiredPluginAttributeFullName => string.Empty;

    IReadOnlyCollection<string> SharedHostAssemblies => [];

    Assembly? BuiltInPluginAssembly => null;

    NuGetVersion DefaultMinHostVersion => new(0, 0, 0);

    /// <summary>Overrides entry detection for a metadata-only type. Return null to use the default contract check.</summary>
    bool? IsEntryType(Type type) => null;

    IReadOnlyList<Uri> CatalogEndpoints => [];

    IReadOnlyList<Uri> RetiredCatalogEndpoints => [];

    /// <summary>Returns fallback artwork for a package that did not declare an icon.</summary>
    Uri? ResolveFallbackArtwork(MarketplacePackage package) => null;

    string RuntimeIdentifier => PluginCatalogOptions.Defaults.RuntimeIdentifier;

    bool IncludePrerelease => PluginCatalogOptions.Defaults.IncludePrerelease;

    long MaxCatalogBytes => PluginCatalogOptions.Defaults.MaxCatalogBytes;

    long MaxManifestBytes => PluginCatalogOptions.Defaults.MaxManifestBytes;

    long MaxFeedDocumentBytes => PluginCatalogOptions.Defaults.MaxFeedDocumentBytes;

    int MaxSourceConcurrency => PluginCatalogOptions.Defaults.MaxSourceConcurrency;

    int MaxPackagesPerManifest => PluginCatalogOptions.Defaults.MaxPackagesPerManifest;

    int MaxReleasesPerPackage => PluginCatalogOptions.Defaults.MaxReleasesPerPackage;

    TimeSpan CacheLifetime => PluginCatalogOptions.Defaults.CacheLifetime;

    TimeSpan RequestTimeout => PluginCatalogOptions.Defaults.RequestTimeout;

    ILoggerFactory? LoggerFactory => null;

    /// <summary>Creates the cache used when a marketplace instance first opens its catalog.</summary>
    IPluginCatalogCache CreateCatalogCache() => new InMemoryPluginCatalogCache();

    /// <summary>Creates the optional lifecycle adapter when a marketplace instance first opens its installer.</summary>
    IPluginInstallLifecycle? CreateInstallLifecycle() => null;
}
