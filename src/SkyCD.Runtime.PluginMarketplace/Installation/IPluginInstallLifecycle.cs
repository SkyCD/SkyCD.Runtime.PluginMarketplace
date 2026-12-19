using System;
using System.Threading;
using System.Threading.Tasks;

namespace SkyCD.Runtime.PluginMarketplace.Installation;

/// <summary>
/// Host hook around plugin activation and removal. A host can prepare external dependencies before the
/// catalog folder is replaced, release them after uninstall, and retry cleanup during startup maintenance.
/// </summary>
public interface IPluginInstallLifecycle
{
    /// <summary>
    /// Runs <paramref name="activate"/> while the host holds any resources the staged plugin requires.
    /// Throw a <see cref="Exceptions.PluginInstallException"/> to report provisioning failure.
    /// </summary>
    Task<PluginInstallResult> ActivateAsync(string pluginId, string contentRoot, string entryAssemblyPath,
        Func<PluginInstallResult> activate, CancellationToken cancellationToken);

    /// <summary>Releases host resources owned by the plugin after it was removed.</summary>
    Task ReleaseAsync(string pluginId, CancellationToken cancellationToken);

    /// <summary>Retries deferred host cleanup, for example deleting unused runtimes on startup.</summary>
    Task RetryCleanupAsync(CancellationToken cancellationToken);
}
