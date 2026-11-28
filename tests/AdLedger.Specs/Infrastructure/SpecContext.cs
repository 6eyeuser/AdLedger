using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AdLedger.Specs.Infrastructure;

public static class SpecContext
{
    public const string HeaderName = "X-Requested-With";
    public const string HeaderValue = "adledger";

    public static SqlServerFixture Fixture { get; set; } = null!;

    public static ApiFactory Api { get; set; } = null!;

    public static HttpClient Client { get; set; } = null!;

    public static HttpResponseMessage? Response { get; set; }

    public static int BluepeakCampaignId { get; set; }

    public static async Task SignInAsync(string email, bool sendHeader = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password = SqlServerFixture.SeedPassword }),
        };

        if (sendHeader)
        {
            request.Headers.Add(HeaderName, HeaderValue);
        }

        var response = await Client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Sign-in for {email} failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        Response = response;
    }

    public static async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
        if (method != HttpMethod.Get)
        {
            request.Headers.Add(HeaderName, HeaderValue);
        }

        Response = await Client.SendAsync(request);
        return Response;
    }

    public static async Task<string> BodyAsync() =>
        Response is null ? string.Empty : await Response.Content.ReadAsStringAsync();

    public static int? BodyTraceId(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("traceId", out var traceId) && traceId.TryGetInt32(out var value)
                ? value
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static HttpStatusCode? StatusCode => Response?.StatusCode;
}
