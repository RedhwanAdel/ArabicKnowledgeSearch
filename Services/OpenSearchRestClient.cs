using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArabicKnowledgeSearch.Services;

/// <summary>
/// عميل خفيف يتواصل مباشرة مع REST API الخاص بـ OpenSearch عبر JSON خام،
/// بدل الاعتماد على مكتبة عميل رسمية، لإبقاء الاستعلامات (knn / hybrid / bulk...)
/// شفافة وسهلة التعديل أثناء تجربة قدرات OpenSearch.
/// </summary>
public class OpenSearchRestClient
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public OpenSearchRestClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<JsonNode?> SendAsync(
        HttpMethod method,
        string path,
        object? body = null,
        string? rawNdjsonBody = null,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(method, path);

        if (rawNdjsonBody is not null)
        {
            request.Content = new StringContent(rawNdjsonBody, Encoding.UTF8, "application/x-ndjson");
        }
        else if (body is not null)
        {
            var json = JsonSerializer.Serialize(body, JsonOpts);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        using var response = await _http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new OpenSearchException($"OpenSearch أعاد {(int)response.StatusCode} عند {method} {path}: {text}");
        }

        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }

    public Task<JsonNode?> GetAsync(string path, CancellationToken ct = default)
        => SendAsync(HttpMethod.Get, path, ct: ct);

    public Task<JsonNode?> PutAsync(string path, object? body, CancellationToken ct = default)
        => SendAsync(HttpMethod.Put, path, body, ct: ct);

    public Task<JsonNode?> PostAsync(string path, object? body, CancellationToken ct = default)
        => SendAsync(HttpMethod.Post, path, body, ct: ct);

    public Task<JsonNode?> DeleteAsync(string path, CancellationToken ct = default)
        => SendAsync(HttpMethod.Delete, path, ct: ct);

    public Task<JsonNode?> PostBulkAsync(string path, string ndjson, CancellationToken ct = default)
        => SendAsync(HttpMethod.Post, path, rawNdjsonBody: ndjson, ct: ct);

    public async Task<bool> ExistsAsync(string path, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, path);
        using var response = await _http.SendAsync(request, ct);
        return response.IsSuccessStatusCode;
    }
}

public class OpenSearchException : Exception
{
    public OpenSearchException(string message) : base(message) { }
}
