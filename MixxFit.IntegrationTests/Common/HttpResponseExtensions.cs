using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace MixxFit.IntegrationTests.Common;

public static class HttpResponseExtensions
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<EndpointResponse<T>> ToEndpointResponse<T>(this HttpResponseMessage response) where T : class
    {
        var raw = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            return new EndpointResponse<T>(response, null, DeserializeOrNull<ProblemDetails>(raw));

        return new EndpointResponse<T>(response, DeserializeOrNull<T>(raw), null);
    }

    public static async Task<EndpointResponse> ToEndpointResponse(this HttpResponseMessage response)
    {
        var raw = await response.Content.ReadAsStringAsync();

        return response.IsSuccessStatusCode
            ? new EndpointResponse(response, null)
            : new EndpointResponse(response, DeserializeOrNull<ProblemDetails>(raw));
    }

    public static SetCookieHeaderValue? GetCookie(this HttpResponseMessage response, string cookieName)
    {
        if (!response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookies))
            return null;

        var cookie = cookies.SingleOrDefault(c => c.StartsWith($"{cookieName}=", StringComparison.Ordinal));

        return cookie is null ? null : SetCookieHeaderValue.Parse(cookie);
    }

    public static void SetCookie(this HttpRequestMessage request, string name, string value)
        => request.Headers.Add(HeaderNames.Cookie, $"{name}={Uri.EscapeDataString(value)}");

    private static T? DeserializeOrNull<T>(string raw) where T : class
        => raw.Length > 0 ? JsonSerializer.Deserialize<T>(raw, JsonOptions) : null;
}
