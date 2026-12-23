using System.Text.Json;

namespace Heimdall.Infrastructure
{
    /// <summary>Shared JSON deserialization helpers that normalize malformed storage payloads to <see cref="InvalidDataException"/>.</summary>
    internal static class InfrastructureJson
    {
        internal static T Deserialize<T>(string json, string errorMessage, JsonSerializerOptions? options = null) where T : class
        {
            try { return JsonSerializer.Deserialize<T>(json, options) ?? throw new InvalidDataException(errorMessage); }
            catch (JsonException ex) { throw new InvalidDataException(errorMessage + " " + ex.Message, ex); }
        }

        internal static T Deserialize<T>(ReadOnlySpan<byte> utf8Json, string emptyMessage, string invalidMessage, JsonSerializerOptions? options = null) where T : class
        {
            try { return JsonSerializer.Deserialize<T>(utf8Json, options) ?? throw new InvalidDataException(emptyMessage); }
            catch (JsonException ex) { throw new InvalidDataException(invalidMessage + " " + ex.Message, ex); }
        }
    }
}
