using System;
using SkyCD.Runtime.PluginMarketplace.Installation;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>Structured notifications from marketplace operations.</summary>
/// <remarks>
/// Handlers run synchronously on the operation's thread. Dispatch UI work through the host's dispatcher
/// and avoid waiting for another operation on the same plugin from a handler. Handler failures are isolated
/// so observers cannot change an operation's result or interrupt another subscriber.
/// </remarks>
public class PluginMarketplaceEvents
{
    public event EventHandler<DiscoveryRootEvent>? DiscoveryRootMissing;

    public event EventHandler<DiscoveryRootFailureEvent>? DiscoveryRootScanFailed;

    public event EventHandler<PluginAssemblySkippedEvent>? PluginAssemblySkipped;

    public event EventHandler<PluginDependencyInspectionFailedEvent>? PluginDependencyInspectionFailed;

    public event EventHandler<InstallDestinationUnavailableEvent>? InstallDestinationUnavailable;

    public event EventHandler<PluginVersionEvent>? PackageStaged;

    public event EventHandler<PackageRejectedEvent>? PackageRejected;

    public event EventHandler<PluginVersionEvent>? PendingOperationCancelled;

    public event EventHandler<PluginFolderEvent>? UnsafeUninstallPath;

    public event EventHandler<PluginFolderEvent>? UninstallDeferred;

    public event EventHandler<PluginFolderEvent>? ExternalPluginRemoved;

    public event EventHandler<PluginFailureEvent>? RuntimeReleaseFailed;

    public event EventHandler<PluginVersionEvent>? PluginUninstalled;

    public event EventHandler<UninstallRestoreFailedEvent>? UninstallRestoreFailed;

    public event EventHandler<PluginFailureEvent>? UninstallCleanupFailed;

    public event EventHandler<PluginActivationFailedEvent>? PluginActivationFailed;

    public event EventHandler<PluginVersionEvent>? PluginActivated;

    public event EventHandler<PluginRollbackFailedEvent>? PluginRollbackFailed;

    public event EventHandler<StagingStorageUnavailableEvent>? StagingStorageUnavailable;

    public event EventHandler<PluginCapabilityEvent>? CapabilityActivating;

    public event EventHandler<PluginCapabilityEvent>? CapabilityActivated;

    public event EventHandler<PluginCapabilityFailureEvent>? CapabilityActivationFailed;

    public event EventHandler<PluginCapabilityEvent>? CapabilityDeactivating;

    public event EventHandler<PluginCapabilityEvent>? CapabilityDeactivated;

    public event EventHandler<PluginCapabilityFailureEvent>? CapabilityDeactivationFailed;

    internal void OnDiscoveryRootMissing(DiscoveryRootEvent data) => Notify(DiscoveryRootMissing, data);

    internal void OnDiscoveryRootScanFailed(DiscoveryRootFailureEvent data) => Notify(DiscoveryRootScanFailed, data);

    internal void OnPluginAssemblySkipped(PluginAssemblySkippedEvent data) => Notify(PluginAssemblySkipped, data);

    internal void OnPluginDependencyInspectionFailed(PluginDependencyInspectionFailedEvent data) => Notify(PluginDependencyInspectionFailed, data);

    internal void OnInstallDestinationUnavailable(InstallDestinationUnavailableEvent data) => Notify(InstallDestinationUnavailable, data);

    internal void OnPackageStaged(PluginVersionEvent data) => Notify(PackageStaged, data);

    internal void OnPackageRejected(PackageRejectedEvent data) => Notify(PackageRejected, data);

    internal void OnPendingOperationCancelled(PluginVersionEvent data) => Notify(PendingOperationCancelled, data);

    internal void OnUnsafeUninstallPath(PluginFolderEvent data) => Notify(UnsafeUninstallPath, data);

    internal void OnUninstallDeferred(PluginFolderEvent data) => Notify(UninstallDeferred, data);

    internal void OnExternalPluginRemoved(PluginFolderEvent data) => Notify(ExternalPluginRemoved, data);

    internal void OnRuntimeReleaseFailed(PluginFailureEvent data) => Notify(RuntimeReleaseFailed, data);

    internal void OnPluginUninstalled(PluginVersionEvent data) => Notify(PluginUninstalled, data);

    internal void OnUninstallRestoreFailed(UninstallRestoreFailedEvent data) => Notify(UninstallRestoreFailed, data);

    internal void OnUninstallCleanupFailed(PluginFailureEvent data) => Notify(UninstallCleanupFailed, data);

    internal void OnPluginActivationFailed(PluginActivationFailedEvent data) => Notify(PluginActivationFailed, data);

    internal void OnPluginActivated(PluginVersionEvent data) => Notify(PluginActivated, data);

    internal void OnPluginRollbackFailed(PluginRollbackFailedEvent data) => Notify(PluginRollbackFailed, data);

    internal void OnStagingStorageUnavailable(StagingStorageUnavailableEvent data) => Notify(StagingStorageUnavailable, data);

    internal void OnCapabilityActivating(PluginCapabilityEvent data) => Notify(CapabilityActivating, data);

    internal void OnCapabilityActivated(PluginCapabilityEvent data) => Notify(CapabilityActivated, data);

    internal void OnCapabilityActivationFailed(PluginCapabilityFailureEvent data) => Notify(CapabilityActivationFailed, data);

    internal void OnCapabilityDeactivating(PluginCapabilityEvent data) => Notify(CapabilityDeactivating, data);

    internal void OnCapabilityDeactivated(PluginCapabilityEvent data) => Notify(CapabilityDeactivated, data);

    internal void OnCapabilityDeactivationFailed(PluginCapabilityFailureEvent data) => Notify(CapabilityDeactivationFailed, data);

    private void Notify<T>(EventHandler<T>? handlers, T data)
    {
        if (handlers is null)
        {
            return;
        }

        foreach (var callback in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                callback(this, data);
            }
            catch (Exception)
            {
                // Notifications are observational, including when a host's subscriber fails.
            }
        }
    }
}

public sealed record DiscoveryRootEvent(string DirectoryPath);

public sealed record DiscoveryRootFailureEvent(string DirectoryPath, Exception Exception);

public enum PluginAssemblySkipReason
{
    UnreadableMetadata,
    LoadFailed
}

public sealed record PluginAssemblySkippedEvent(string AssemblyPath, PluginAssemblySkipReason Reason,
    Exception? Exception);

public sealed record PluginDependencyInspectionFailedEvent(string? AssemblyName, Exception Exception);

public sealed record InstallDestinationUnavailableEvent(string PackageId, string InstallRoot, Exception Exception);

public sealed record PluginVersionEvent(string PluginId, string Version);

public sealed record PackageRejectedEvent(string PackageId, string Version, PluginInstallFailureReason Reason, Exception Exception);

public sealed record PluginFolderEvent(string PluginId, string Folder);

public sealed record PluginFailureEvent(string PluginId, Exception Exception);

public sealed record UninstallRestoreFailedEvent(string PluginId, string InstallFolder, string UninstallFolder, Exception Exception);

public sealed record PluginActivationFailedEvent(string PluginId, string Version, PluginInstallFailureReason Reason, string? PreviousVersion, bool RollbackAttempted, Exception Exception);

public sealed record PluginRollbackFailedEvent(string PluginId, string InstallFolder, string? BackupPath, Exception Exception);

public sealed record StagingStorageUnavailableEvent(string PluginId, string StagingRoot, Exception Exception);

public sealed record PluginCapabilityEvent(string PluginId, Type CapabilityType);

public sealed record PluginCapabilityFailureEvent(string PluginId, Type CapabilityType, Exception Exception);
