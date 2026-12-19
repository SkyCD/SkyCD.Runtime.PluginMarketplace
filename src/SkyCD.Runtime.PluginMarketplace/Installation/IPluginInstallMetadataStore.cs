using System.Collections.Generic;

namespace SkyCD.Runtime.PluginMarketplace.Installation;

/// <summary>
/// Persistence boundary for catalog install metadata: ownership receipts and pending operations. The default
/// implementation stores JSON documents beside the installed plugin files; a host can implement this interface
/// with its own storage (for example a database) to keep the installed list without writing metadata files.
/// Plugin payloads and staging content remain in the configured <see cref="PluginInstallLayout"/>.
/// </summary>
public interface IPluginInstallMetadataStore
{
    /// <summary>True when a receipt is stored for the plugin id.</summary>
    /// <param name="pluginId">Catalog plugin id.</param>
    /// <param name="installFolder">Install folder for folder-backed stores; external stores may ignore it.</param>
    bool HasReceipt(string pluginId, string installFolder);

    /// <summary>
    /// True when any receipt is stored for the folder. Used before removing an external folder, whose name
    /// may not match a catalog plugin id. External stores return false when they cannot map folders.
    /// </summary>
    bool HasReceiptAtFolder(string installFolder) => false;

    /// <summary>Reads the receipt, or <see langword="null"/> when it is missing or unreadable.</summary>
    PluginInstallReceipt? TryReadReceipt(string pluginId, string installFolder);

    /// <summary>Reads the receipt and throws when it is missing, unreadable or written by a newer schema.</summary>
    PluginInstallReceipt ReadReceipt(string pluginId, string installFolder);

    /// <summary>Stores or replaces the receipt for <see cref="PluginInstallReceipt.PluginId"/>.</summary>
    void WriteReceipt(string pluginId, string installFolder, PluginInstallReceipt receipt);

    /// <summary>Removes the stored receipt, if present.</summary>
    void DeleteReceipt(string pluginId, string installFolder);

    /// <summary>All stored active receipts keyed by plugin id.</summary>
    IReadOnlyDictionary<string, PluginInstallReceipt> ReadReceipts();

    /// <summary>Reads the pending operation for the plugin id, or <see langword="null"/> when none exists.</summary>
    PluginInstallOperation? TryReadPending(string pluginId);

    /// <summary>Persists a pending operation durably before the operation returns.</summary>
    void WritePending(PluginInstallOperation operation);

    /// <summary>Removes the pending operation, if present.</summary>
    void DeletePending(string pluginId);

    /// <summary>Pending operation plugin ids, ordered by plugin id for deterministic startup application.</summary>
    IReadOnlyList<string> ListPendingPluginIds();
}
