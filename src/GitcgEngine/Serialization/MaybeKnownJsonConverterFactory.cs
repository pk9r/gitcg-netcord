using System.Text.Json;
using System.Text.Json.Serialization;
using GitcgEngine.Model;

namespace GitcgEngine.Serialization;

/// <summary>
/// Serializes <see cref="MaybeKnown{T}"/> as JSON null when unknown, or the underlying value when known.
/// </summary>
public sealed class MaybeKnownJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType &&
        typeToConvert.GetGenericTypeDefinition() == typeof(MaybeKnown<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var valueType = typeToConvert.GetGenericArguments()[0];
        var converterType = typeof(MaybeKnownJsonConverter<>).MakeGenericType(valueType);
        return (JsonConverter)Activator.CreateInstance(converterType)!;
    }

    private sealed class MaybeKnownJsonConverter<T> : JsonConverter<MaybeKnown<T>>
    {
        public override MaybeKnown<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return MaybeKnown<T>.Unknown;
            }

            var value = JsonSerializer.Deserialize<T>(ref reader, options);
            return value is null ? MaybeKnown<T>.Unknown : MaybeKnown<T>.Known(value);
        }

        public override void Write(Utf8JsonWriter writer, MaybeKnown<T> value, JsonSerializerOptions options)
        {
            if (!value.TryGetValue(out var actual))
            {
                writer.WriteNullValue();
                return;
            }

            JsonSerializer.Serialize(writer, actual, options);
        }
    }
}
