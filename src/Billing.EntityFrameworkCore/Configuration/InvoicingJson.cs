using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal static class InvoicingJson
{
    private const string JsonColumn = "jsonb";

    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter(), new ChargeCodeJsonConverter() },
    };

    public static PropertyBuilder<T> HasJsonConversion<T>(this PropertyBuilder<T> property)
        where T : class? =>
        property
            .HasConversion(value => JsonSerializer.Serialize(value, Options), stored => Read<T>(stored))
            .HasColumnType(JsonColumn);

    private static T Read<T>(string stored) =>
        JsonSerializer.Deserialize<T>(stored, Options) ?? throw new JsonException($"Stored {typeof(T).Name} is null.");

    private sealed class ChargeCodeJsonConverter : JsonConverter<ChargeCode>
    {
        public override ChargeCode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            ChargeCode.Parse(reader.GetString() ?? throw new JsonException("A charge code is null."));

        public override void Write(Utf8JsonWriter writer, ChargeCode value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }
}
