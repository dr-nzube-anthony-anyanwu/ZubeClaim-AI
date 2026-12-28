using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ZubeClaim.Tests.Support;

/// <summary>Behaves like our website in one browser: HTTPS, cookies, and the anti-forgery token on every change.</summary>
public sealed class SecureClient(ApiFactory factory) : IDisposable
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public HttpClient Http { get; } = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    });

    public Task<HttpResponseMessage> GetAsync(string path) => Http.GetAsync(path, Cancel);

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null)
    {
        var csrf = await Http.GetFromJsonAsync<JsonElement>("/api/v1/auth/csrf", Cancel);
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body ?? new { }) };
        request.Headers.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        return await Http.SendAsync(request, Cancel);
    }

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public Task<HttpResponseMessage> SignInAsync(string email, string password, string? code = null, string? recoveryCode = null) =>
        PostAsync("/api/v1/auth/sign-in", new { email, password, code, recoveryCode });

    public async Task<JsonElement> JsonAsync(string path)
    {
        using var response = await GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    public async Task<HttpStatusCode> StatusAsync(string path)
    {
        using var response = await GetAsync(path);
        return response.StatusCode;
    }

    public void Dispose() => Http.Dispose();
}
