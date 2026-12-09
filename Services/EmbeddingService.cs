using System.Net.Http.Json;
using System.Text.Json;
using ArabicKnowledgeSearch.Options;
using Microsoft.Extensions.Options;

namespace ArabicKnowledgeSearch.Services;

public interface IEmbeddingService
{
    Task<float[]> GetEmbeddingAsync(string text, CancellationToken ct = default);
}

/// <summary>
/// يولّد المتجهات (embeddings) عبر خادم Ollama المحلي باستخدام نموذج bge-m3.
/// يعتمد على نقطة النهاية /api/embeddings الخاصة بـ Ollama.
/// </summary>
public class OllamaEmbeddingService : IEmbeddingService
{
    private readonly HttpClient _http;
    private readonly OllamaOptions _options;

    public OllamaEmbeddingService(HttpClient http, IOptions<OllamaOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<float[]> GetEmbeddingAsync(string text, CancellationToken ct = default)
    {
        var payload = new { model = _options.Model, prompt = text };
        using var response = await _http.PostAsJsonAsync("/api/embeddings", payload, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"فشل استدعاء Ollama لتوليد الـ embedding (تأكد أن Ollama يعمل وأن الموديل '{_options.Model}' مُنزّل عبر 'ollama pull {_options.Model}'): " +
                $"{(int)response.StatusCode} - {body}");
        }

        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("embedding", out var embeddingElement))
        {
            throw new InvalidOperationException($"استجابة Ollama لا تحتوي على حقل embedding: {body}");
        }

        var result = new float[embeddingElement.GetArrayLength()];
        var i = 0;
        foreach (var val in embeddingElement.EnumerateArray())
        {
            result[i++] = val.GetSingle();
        }

        return result;
    }
}
