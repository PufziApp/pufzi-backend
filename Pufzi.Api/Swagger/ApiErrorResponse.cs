using System.Text.Json.Serialization;

namespace Pufzi.Api.Swagger;

public sealed class ApiErrorResponse
{
    [JsonPropertyName("statusCode")]
    public int StatusCode { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}