using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Runtime.PluginMarketplace.Factories;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Exceptions;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Transport;

namespace SkyCD.Runtime.PluginMarketplace.Marketplace.Services;

/// <summary>Fetches publisher-owned marketplace artwork and caches it for the lifetime of the catalog snapshot.</summary>
public sealed class MarketplacePluginArtwork : IDisposable
{
    private readonly PluginCatalogOptions options;
    private readonly HttpsPluginSourceFetcher fetcher = HttpsPluginSourceFetcher.CreateDefault(
        new PluginCatalogOptions { RequestTimeout = TimeSpan.FromSeconds(4) });
    private readonly ConditionalWeakTable<PluginCatalogSnapshot, PluginCatalogSnapshot> loadedSnapshots = new();

    public MarketplacePluginArtwork(PluginCatalogOptions? options = null)
    {
        this.options = options ?? new PluginCatalogOptions();
    }

    public async Task<PluginCatalogSnapshot> LoadAsync(PluginCatalogSnapshot snapshot, CancellationToken cancellationToken)
    {
        if (loadedSnapshots.TryGetValue(snapshot, out var loaded))
        {
            return loaded;
        }

        var packages = snapshot.Packages.ToArray();
        await Parallel.ForEachAsync(Enumerable.Range(0, packages.Length), new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = 12
        }, async (index, token) =>
        {
            var package = packages[index];
            if (GetIconUri(package, options) is not { } uri)
            {
                return;
            }

            try
            {
                var bytes = await fetcher.GetBytesAsync(uri, PluginIconResolver.MaxIconBytes,
                    "image/vnd.microsoft.icon", token).ConfigureAwait(false);
                using var stream = new MemoryStream(bytes, writable: false);
                var frame = PluginIconResolver.ReadFrames(stream)
                    .MinBy(static frame => Math.Abs(frame.Size - 64));
                if (frame is not null && frame.Png.Length >= 24 &&
                    frame.Png.AsSpan(12, 4).SequenceEqual("IHDR"u8) &&
                    BinaryPrimitives.ReadUInt32BigEndian(frame.Png.AsSpan(16, 4)) == frame.Size &&
                    BinaryPrimitives.ReadUInt32BigEndian(frame.Png.AsSpan(20, 4)) == frame.Size)
                {
                    packages[index] = package with { IconPng = frame.Png };
                }
            }
            catch (Exception exception) when (exception is PluginSourceUnavailableException or
                       PluginSourceProtocolException or PluginSourceResponseTooLargeException)
            {
                // Artwork is optional even when the publisher URL is unavailable.
            }
        }).ConfigureAwait(false);

        return loadedSnapshots.GetValue(snapshot, _ => snapshot with { Packages = packages });
    }

    internal static Uri? GetIconUri(MarketplacePackage package, PluginCatalogOptions? options = null)
    {
        var icon = package.Icon?.Trim();
        if (icon is { Length: <= 255 } && icon.StartsWith("./", StringComparison.Ordinal) &&
            icon.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && icon.Length > "./.ico".Length &&
            IsFileName(icon[2..]) &&
            package.SourceUri.IsAbsoluteUri && package.SourceUri.Scheme == Uri.UriSchemeHttps &&
            string.IsNullOrEmpty(package.SourceUri.UserInfo))
        {
            return Uri.TryCreate(package.SourceUri, icon, out var publisherIcon) ? publisherIcon : null;
        }

        if (!string.IsNullOrEmpty(icon))
        {
            return null;
        }

        var fallback = options?.FallbackArtworkResolver?.Invoke(package);
        return fallback is { IsAbsoluteUri: true } &&
               fallback.Scheme == Uri.UriSchemeHttps &&
               string.IsNullOrEmpty(fallback.UserInfo)
            ? fallback
            : null;
    }

    public void Dispose() => fetcher.Dispose();

    private static bool IsFileName(string value) =>
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_');
}
