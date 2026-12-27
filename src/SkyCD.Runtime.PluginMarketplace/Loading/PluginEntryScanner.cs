using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace SkyCD.Runtime.PluginMarketplace.Loading;

/// <summary>
/// Finds plugin entry assemblies without executing them (issue #1229). Candidate DLLs are read
/// through a metadata-only context, so a stray or broken file below the plugin folder can never
/// run code during discovery; only assemblies that actually declare capabilities are loaded.
/// </summary>
public static class PluginEntryScanner
{
    /// <summary>
    /// Entry-assembly candidates below one discovery root. The enumeration still walks the tree
    /// (build outputs nest under <c>bin/</c>), but every file is metadata-read only. Orphaned build
    /// outputs, reference folders, and Marketplace working folders below the root are excluded. Only capability-declaring
    /// assemblies are returned.
    /// The token aborts a walk that a newer scan superseded.
    /// </summary>
    public static IReadOnlyList<string> FindEntryAssemblyPaths(
        string directory,
        PathAssemblyResolver resolver,
        IMarketplacePluginConfiguration options,
        CancellationToken cancellationToken = default) =>
        FindEntryAssemblies(directory, resolver, options, cancellationToken).Select(entry => entry.Path).ToArray();

    internal static IReadOnlyList<(string Path, Guid ModuleVersionId)> FindEntryAssemblies(
        string directory,
        PathAssemblyResolver resolver,
        IMarketplacePluginConfiguration options,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(options);

        if (!Directory.Exists(directory))
        {
            return [];
        }

        var paths = FindCandidateAssemblyPaths(directory, options, cancellationToken)
            .OrderBy(static candidate => GetPriority(candidate.RelativePath))
            .ThenBy(static candidate => candidate.FullPath, StringComparer.OrdinalIgnoreCase)
            .Select(static candidate => candidate.FullPath)
            .ToArray();

        var entryModules = new Dictionary<string, Guid>(StringComparer.Ordinal);
        // A metadata context binds one build per assembly identity, just like a runtime load context.
        // Match the runtime's folder isolation while keeping the original candidate order.
        foreach (var folderPaths in paths.GroupBy(Path.GetDirectoryName, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var metadataContext = new MetadataLoadContext(resolver);
            foreach (var path in folderPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (DeclaresCapabilities(metadataContext, path, options, out var moduleVersionId))
                {
                    entryModules.Add(path, moduleVersionId);
                }
            }
        }

        return paths.Where(entryModules.ContainsKey).Select(path => (path, entryModules[path])).ToArray();
    }

    /// <summary>
    /// Files that failed even the metadata read (not valid .NET assemblies). Reported, never executed.
    /// </summary>
    public static IReadOnlyList<string> FindUnreadableAssemblyPaths(
        string directory,
        IMarketplacePluginConfiguration options,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(options);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var unreadable = new List<string>();
        foreach (var (file, _) in FindCandidateAssemblyPaths(directory, options, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                _ = AssemblyName.GetAssemblyName(file);
            }
            catch (Exception)
            {
                unreadable.Add(file);
            }
        }

        return unreadable;
    }

    private static IEnumerable<(string FullPath, string RelativePath)> FindCandidateAssemblyPaths(
        string directory, IMarketplacePluginConfiguration options, CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(directory);
        foreach (var path in EnumerateDllFiles(root, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = Path.GetRelativePath(root, path);
            if (IsCandidatePluginAssemblyPath(root, relativePath, options))
            {
                yield return (path, relativePath);
            }
        }
    }

    private static IReadOnlyList<string> EnumerateDllFiles(string directory, CancellationToken cancellationToken)
    {
        var files = new List<string>();
        try
        {
            files.AddRange(EnumerateDiscoverableDllFiles(directory, cancellationToken));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // An unreadable subtree leaves the folder without candidates, as before.
            return [];
        }

        return files;
    }

    internal static IEnumerable<string> EnumerateDiscoverableDllFiles(string directory, CancellationToken cancellationToken)
    {
        var pending = new Queue<string>();
        pending.Enqueue(directory);
        while (pending.TryDequeue(out var folder))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in Directory.EnumerateDirectories(folder))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(child);
                if (!name.StartsWith(".backup-", StringComparison.OrdinalIgnoreCase) &&
                    !name.StartsWith(".replace-", StringComparison.OrdinalIgnoreCase) &&
                    !name.StartsWith(".uninstall-", StringComparison.OrdinalIgnoreCase))
                {
                    pending.Enqueue(child);
                }
            }

            foreach (var file in Directory.EnumerateFiles(folder, "*.dll"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return file;
            }
        }
    }

    private static bool DeclaresCapabilities(
        MetadataLoadContext metadataContext, string assemblyPath, IMarketplacePluginConfiguration options,
        out Guid moduleVersionId)
    {
        moduleVersionId = default;
        System.Reflection.Assembly metadataAssembly;
        try
        {
            metadataAssembly = metadataContext.LoadFromAssemblyPath(assemblyPath);
            moduleVersionId = metadataAssembly.ManifestModule.ModuleVersionId;
        }
        catch (Exception)
        {
            return false;
        }

        Type[] types;
        try
        {
            types = metadataAssembly.GetTypes();
        }
        catch (Exception)
        {
            return false;
        }

        try
        {
            // A single unresolved constructor or interface must not abort the directory scan.
            // MetadataLoadContext throws when a referenced type is missing; that file is not an entry.
            return types.Any(type => options.IsEntryType(type) ??
                (!type.IsAbstract && MatchesMetadataContract(type, options.ContractInterfaces) &&
                 type.GetConstructors().Any(static constructor => constructor.GetParameters().Length == 0)));
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Checks host interface identities against those in a metadata-only load context.</summary>
    public static bool MatchesMetadataContract(Type candidate, IReadOnlyList<Type> contractInterfaces) =>
        candidate.GetInterfaces().Any(face => contractInterfaces.Any(contract => MatchesInterface(face, contract)));

    private static bool MatchesInterface(Type face, Type contract)
    {
        if (!string.Equals(face.FullName, contract.FullName, StringComparison.Ordinal))
        {
            return false;
        }

        var candidateAssembly = face.Assembly.GetName();
        var contractAssembly = contract.Assembly.GetName();
        return AssemblyName.ReferenceMatchesDefinition(candidateAssembly, contractAssembly) &&
               (candidateAssembly.GetPublicKeyToken() ?? []).SequenceEqual(contractAssembly.GetPublicKeyToken() ?? []);
    }

    private static bool IsCandidatePluginAssemblyPath(string root, string relativePath, IMarketplacePluginConfiguration options)
    {
        var fileName = Path.GetFileName(relativePath);
        if (PluginLoadContext.IsSharedHostAssembly(Path.GetFileNameWithoutExtension(fileName),
                options.SharedHostAssemblies))
        {
            return false;
        }

        var normalized = Path.DirectorySeparatorChar + relativePath;
        var objSegment = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        var refSegment = $"{Path.DirectorySeparatorChar}ref{Path.DirectorySeparatorChar}";
        var refIntSegment = $"{Path.DirectorySeparatorChar}refint{Path.DirectorySeparatorChar}";

        return !normalized.Contains(objSegment, StringComparison.OrdinalIgnoreCase) &&
               !normalized.Contains(refSegment, StringComparison.OrdinalIgnoreCase) &&
               !normalized.Contains(refIntSegment, StringComparison.OrdinalIgnoreCase) &&
               !IsOrphanedBuildOutput(root, relativePath);
    }

    /// <summary>
    /// Build output belongs to the project folder that holds its <c>bin</c>. When that project is gone, the
    /// leftover output would keep resurrecting a removed plugin, so it is skipped. Only folders below
    /// the configured root are examined.
    /// </summary>
    private static bool IsOrphanedBuildOutput(string root, string relativePath)
    {
        var segments = relativePath.Split(Path.DirectorySeparatorChar);
        var binIndex = Array.FindLastIndex(segments, segment =>
            string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase));
        if (binIndex < 0)
        {
            return false;
        }

        var projectDirectory = Path.Combine(root, string.Join(Path.DirectorySeparatorChar, segments, 0, binIndex));
        try
        {
            return !Directory.EnumerateFiles(projectDirectory, "*.csproj", SearchOption.TopDirectoryOnly).Any();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
                                              or NotSupportedException)
        {
            return true;
        }
    }

    private static int GetPriority(string relativePath)
    {
        var normalized = Path.DirectorySeparatorChar + relativePath;
        var releaseSegment =
            $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}";
        var debugSegment =
            $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}";

        if (normalized.Contains(releaseSegment, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (normalized.Contains(debugSegment, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        return 2;
    }
}
