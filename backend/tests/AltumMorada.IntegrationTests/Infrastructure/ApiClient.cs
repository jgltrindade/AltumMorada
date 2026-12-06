using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AltumMorada.IntegrationTests.Infrastructure;

/// <summary>
/// Cliente HTTP que simula o navegador: guarda cookies (inclusive para inspeção/manipulação nos testes)
/// e envia o cabeçalho X-CSRF-Token copiado do cookie am_csrf, como faz o frontend.
/// </summary>
public sealed class ApiClient(HttpClient http) : IDisposable
{
    public Dictionary<string, string> Cookies { get; } = new();
    public List<string> LastSetCookieHeaders { get; } = [];
    public bool SendCsrfHeader { get; set; } = true;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);
        if (Cookies.Count > 0) request.Headers.Add("Cookie", string.Join("; ", Cookies.Select(c => $"{c.Key}={c.Value}")));
        if (SendCsrfHeader && method != HttpMethod.Get && Cookies.TryGetValue("am_csrf", out var csrf))
            request.Headers.Add("X-CSRF-Token", csrf);

        var response = await http.SendAsync(request);
        LastSetCookieHeaders.Clear();
        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            foreach (var header in setCookies)
            {
                LastSetCookieHeaders.Add(header);
                var pair = header.Split(';')[0];
                var idx = pair.IndexOf('=');
                var name = pair[..idx];
                var value = pair[(idx + 1)..];
                var expired = header.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase);
                if (expired || value.Length == 0) Cookies.Remove(name);
                else Cookies[name] = value;
            }
        }
        return response;
    }

    /// <summary>Envia um arquivo em multipart/form-data (campo "file"), com CSRF e cookies como os demais.</summary>
    public Task<HttpResponseMessage> UploadAsync(string url, byte[] content, string fileName, string contentType = "application/octet-stream") =>
        UploadAsync(url, content, fileName, new Dictionary<string, string>(), contentType);

    /// <summary>Multipart com campos de formulário adicionais (ex.: target, targetId, category).</summary>
    public async Task<HttpResponseMessage> UploadAsync(string url, byte[] content, string fileName, IReadOnlyDictionary<string, string> fields,
        string contentType = "application/octet-stream")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields) form.Add(new StringContent(value), name);
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        request.Content = form;
        if (Cookies.Count > 0) request.Headers.Add("Cookie", string.Join("; ", Cookies.Select(c => $"{c.Key}={c.Value}")));
        if (SendCsrfHeader && Cookies.TryGetValue("am_csrf", out var csrf)) request.Headers.Add("X-CSRF-Token", csrf);
        return await http.SendAsync(request);
    }

    public Task<HttpResponseMessage> GetAsync(string url) => SendAsync(HttpMethod.Get, url);
    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => SendAsync(HttpMethod.Post, url, body);
    public Task<HttpResponseMessage> PutAsync(string url, object body) => SendAsync(HttpMethod.Put, url, body);
    public Task<HttpResponseMessage> DeleteAsync(string url) => SendAsync(HttpMethod.Delete, url);

    public async Task<HttpResponseMessage> LoginAsync(string email, string password = ApiFactory.Password)
    {
        await GetAsync("/api/auth/csrf");
        return await PostAsync("/api/auth/login", new { email, password });
    }

    public async Task LoginOrFailAsync(string email, string password = ApiFactory.Password)
    {
        var response = await LoginAsync(email, password);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"Login falhou ({response.StatusCode}): {await response.Content.ReadAsStringAsync()}");
    }

    public static async Task<JsonNode> ReadJsonAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

    public static async Task<string?> ErrorCodeAsync(HttpResponseMessage response) =>
        (await ReadJsonAsync(response))["code"]?.GetValue<string>();

    public void Dispose() => http.Dispose();
}
