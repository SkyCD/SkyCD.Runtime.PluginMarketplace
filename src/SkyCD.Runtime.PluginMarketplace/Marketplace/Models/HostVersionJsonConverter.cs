using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using NuGet.Versioning;

namespace SkyCD.Runtime.PluginMarketplace.Marketplace.Models;

internal sealed class HostVersionJsonConverter : JsonConverter<NuGetVersion>
{
    public override NuGetVersion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && NuGetVersion.TryParse(reader.GetString(), out var version))
        {
            return version;
        }

        throw new JsonException("Invalid plugin host version.");
    }

    public override void Write(Utf8JsonWriter writer, NuGetVersion value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToNormalizedString());
}
