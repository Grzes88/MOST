using System.Text.Json;
using System.Text.Json.Serialization;

namespace Most.IntegrationTests;

/// <summary>Reads API responses the way the API writes them: web defaults with enums as text.</summary>
internal static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
