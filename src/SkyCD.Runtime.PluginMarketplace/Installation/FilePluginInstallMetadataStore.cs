using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Installation.Exceptions;

namespace SkyCD.Runtime.PluginMarketplace.Installation;

/// <summary>Default metadata store: receipts live in install folders and pending markers in the staging area.</summary>
internal sealed class FilePluginInstallMetadataStore(PluginInstallLayout layout) : IPluginInstallMetadataStore
{
    private const int MaxReceiptScanDepth = 8;

    public bool HasReceipt(string pluginId, string installFolder) =>
        File.Exists(ReceiptPath(installFolder));

    public bool HasReceiptAtFolder(string installFolder) =>
        File.Exists(ReceiptPath(installFolder));

    public PluginInstallReceipt? TryReadReceipt(string pluginId, string installFolder) =>
        PluginInstallJson.TryRead<PluginInstallReceipt>(ReceiptPath(installFolder));

    public PluginInstallReceipt ReadReceipt(string pluginId, string installFolder) =>
        PluginInstallJson.ReadReceipt(pluginId, ReceiptPath(installFolder));

    public void WriteReceipt(string pluginId, string installFolder, PluginInstallReceipt receipt) =>
        PluginInstallJson.Write(ReceiptPath(installFolder), receipt);

    public void DeleteReceipt(string pluginId, string installFolder)
    {
        var path = ReceiptPath(installFolder);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public IReadOnlyDictionary<string, PluginInstallReceipt> ReadReceipts()
    {
        var receipts = new Dictionary<string, PluginInstallReceipt>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(layout.PluginRoot))
        {
            return receipts;
        }

        foreach (var receiptPath in EnumerateReceiptPaths(layout.PluginRoot, 0))
        {
            var installFolder = Path.GetDirectoryName(receiptPath)!;
            var pluginId = Path.GetFileName(installFolder);
            if (!PluginInstallLayout.IsValidPluginId(pluginId) ||
                !layout.IsStrictlyWithinPluginRoot(installFolder) ||
                !string.Equals(Path.GetDirectoryName(installFolder), layout.PluginRoot,
                    StringComparison.OrdinalIgnoreCase))
            {
                // Backup and other temporary folders cannot be active install folders.
                continue;
            }

            var receipt = PluginInstallJson.TryRead<PluginInstallReceipt>(receiptPath);
            if (receipt is not null)
            {
                receipts[pluginId] = receipt;
            }
        }

        return receipts;
    }

    public PluginInstallOperation? TryReadPending(string pluginId) =>
        PluginInstallJson.TryRead<PluginInstallOperation>(layout.ResolvePendingPath(pluginId));

    public void WritePending(PluginInstallOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (!PluginInstallLayout.IsValidPluginId(operation.PluginId))
        {
            throw new PluginInstallDestinationException(operation.PluginId,
                "the plugin id is not a safe folder name");
        }

        var path = layout.ResolvePendingPath(operation.PluginId);
        if (!layout.IsWithinStaging(path) ||
            !string.Equals(Path.GetDirectoryName(path), Path.Combine(layout.StagingRoot, "pending"),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new PluginInstallDestinationException(operation.PluginId,
                "the pending marker would be written outside the staging area");
        }

        PluginInstallJson.Write(path, operation);
    }

    public void DeletePending(string pluginId)
    {
        var path = layout.ResolvePendingPath(pluginId);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public IReadOnlyList<string> ListPendingPluginIds()
    {
        var directory = Path.Combine(layout.StagingRoot, "pending");
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
            .Select(static path => Path.GetFileNameWithoutExtension(path))
            .OrderBy(static pluginId => pluginId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string ReceiptPath(string installFolder) =>
        Path.Combine(installFolder, PluginInstallLayout.ReceiptFileName);

    private static IEnumerable<string> EnumerateReceiptPaths(string directory, int depth)
    {
        if (depth > MaxReceiptScanDepth)
        {
            yield break;
        }

        IEnumerable<string> entries;
        try
        {
            entries = Directory.EnumerateFileSystemEntries(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (var entry in entries)
        {
            if (Directory.Exists(entry))
            {
                foreach (var nested in EnumerateReceiptPaths(entry, depth + 1))
                {
                    yield return nested;
                }
            }
            else if (string.Equals(Path.GetFileName(entry), PluginInstallLayout.ReceiptFileName,
                         StringComparison.OrdinalIgnoreCase))
            {
                yield return entry;
            }
        }
    }
}
