using System;
using System.Collections.Generic;

namespace SkyCD.Runtime.PluginMarketplace.Marketplace.Services;

/// <summary>
/// Persistence boundary for the repository manifest URLs the user added on top of the built-in catalog.
/// The default <see cref="PluginRepositorySourceStore"/> keeps the list in memory; a host can implement this
/// interface with its own storage (for example a database) so the list survives restarts. The catalog reads
/// <see cref="Sources"/> on every resolution, so a saved change applies without recreating the service.
/// </summary>
public interface IPluginRepositorySourceStore
{
    /// <summary>The configured repository manifests, in the order the user entered them.</summary>
    IReadOnlyList<Uri> Sources { get; }

    /// <summary>
    /// Replaces the stored list with the valid entries from <paramref name="uris"/>; returns whether it
    /// actually changed so the catalog knows to drop its last known good results. Only absolute HTTPS URLs
    /// without credentials that are not a built-in catalog address are kept; use
    /// <see cref="PluginRepositorySourceStore.Normalize"/> to apply the same rules.
    /// </summary>
    bool SetSources(IEnumerable<Uri>? uris);
}
