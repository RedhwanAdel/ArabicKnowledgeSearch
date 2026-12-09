using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ArabicKnowledgeSearch.Models;
using ArabicKnowledgeSearch.Options;
using Microsoft.Extensions.Options;

namespace ArabicKnowledgeSearch.Services;

public interface IOpenSearchIndexService
{
    Task CreateIndexAsync(bool recreate, CancellationToken ct = default);
    Task DeleteIndexAsync(CancellationToken ct = default);
    Task CreateHybridPipelineAsync(double textWeight, double vectorWeight, CancellationToken ct = default);
    Task<IndexStatusDto> GetStatusAsync(CancellationToken ct = default);
    Task<SyncResultDto> SyncFromSqlAsync(int batchSize, int? maxRecords, CancellationToken ct = default);
}

public class OpenSearchIndexService : IOpenSearchIndexService
{
    private readonly OpenSearchRestClient _client;
    private readonly ISqlArticleRepository _repository;
    private readonly IEmbeddingService _embeddingService;
    private readonly OpenSearchOptions _options;
    private readonly OllamaOptions _ollamaOptions;
    private readonly ILogger<OpenSearchIndexService> _logger;

    public OpenSearchIndexService(
        OpenSearchRestClient client,
        ISqlArticleRepository repository,
        IEmbeddingService embeddingService,
        IOptions<OpenSearchOptions> options,
        IOptions<OllamaOptions> ollamaOptions,
        ILogger<OpenSearchIndexService> logger)
    {
        _client = client;
        _repository = repository;
        _embeddingService = embeddingService;
        _options = options.Value;
        _ollamaOptions = ollamaOptions.Value;
        _logger = logger;
    }

    public async Task CreateIndexAsync(bool recreate, CancellationToken ct = default)
    {
        var exists = await _client.ExistsAsync($"/{_options.IndexName}", ct);
        if (exists)
        {
            if (!recreate) return;
            await _client.DeleteAsync($"/{_options.IndexName}", ct);
        }

        var body = new
        {
            settings = new Dictionary<string, object>
            {
                ["index.knn"] = true
            },
            mappings = new
            {
                properties = new Dictionary<string, object>
                {
                    ["sourceId"] = new { type = "keyword" },
                    ["title"] = new { type = "text", analyzer = "arabic" },
                    ["content"] = new { type = "text", analyzer = "arabic" },
                    ["url"] = new { type = "keyword" },
                    ["hash"] = new { type = "keyword" },
                    ["metadata"] = new { type = "text" },
                    ["vector"] = new
                    {
                        type = "knn_vector",
                        dimension = _ollamaOptions.EmbeddingDimension,
                        method = new
                        {
                            name = "hnsw",
                            space_type = "cosinesimil",
                            engine = "faiss",
                            parameters = new { ef_construction = 128, m = 24 }
                        }
                    }
                }
            }
        };

        await _client.PutAsync($"/{_options.IndexName}", body, ct);
    }

    public async Task DeleteIndexAsync(CancellationToken ct = default)
    {
        var exists = await _client.ExistsAsync($"/{_options.IndexName}", ct);
        if (exists)
        {
            await _client.DeleteAsync($"/{_options.IndexName}", ct);
        }
    }

    public async Task CreateHybridPipelineAsync(double textWeight, double vectorWeight, CancellationToken ct = default)
    {
        var body = new
        {
            description = "خط معالجة لدمج نتائج البحث النصي (BM25) والدلالي (kNN) في بحث هجين (Hybrid Search)",
            phase_results_processors = new object[]
     {
        new Dictionary<string, object>
        {
            ["normalization-processor"] = new
            {
                normalization = new
                {
                    technique = "min_max"
                },
                combination = new
                {
                    technique = "arithmetic_mean",
                    parameters = new
                    {
                        weights = new[] { textWeight, vectorWeight }
                    }
                }
            }
        }
     }
        };

        await _client.PutAsync($"/_search/pipeline/{_options.PipelineName}", body, ct);
    }

    public async Task<IndexStatusDto> GetStatusAsync(CancellationToken ct = default)
    {
        var exists = await _client.ExistsAsync($"/{_options.IndexName}", ct);
        if (!exists)
        {
            return new IndexStatusDto { Exists = false };
        }

        var countResult = await _client.GetAsync($"/{_options.IndexName}/_count", ct);
        var healthResult = await _client.GetAsync($"/_cluster/health/{_options.IndexName}", ct);

        return new IndexStatusDto
        {
            Exists = true,
            DocumentCount = countResult?["count"]?.GetValue<long>(),
            Health = healthResult?["status"]?.GetValue<string>()
        };
    }

    public async Task<SyncResultDto> SyncFromSqlAsync(int batchSize, int? maxRecords, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new SyncResultDto();

        var total = await _repository.GetCountAsync(ct);
        var toProcess = maxRecords.HasValue ? Math.Min(maxRecords.Value, total) : total;

        var skip = 0;
        while (skip < toProcess)
        {
            ct.ThrowIfCancellationRequested();

            var take = Math.Min(batchSize, toProcess - skip);
            var batch = await _repository.GetPageAsync(skip, take, ct);
            if (batch.Count == 0) break;

            var documents = new List<ArticleDocument>();
            foreach (var article in batch)
            {
                result.TotalRead++;
                try
                {
                    var textForEmbedding = BuildEmbeddingText(article);
                    var vector = await _embeddingService.GetEmbeddingAsync(textForEmbedding, ct);

                    documents.Add(new ArticleDocument
                    {
                        Id = article.Id.ToString(),
                        SourceId = article.SourceId,
                        Title = article.Title,
                        Content = article.Content,
                        Url = article.Url,
                        Hash = article.Hash,
                        Metadata = article.Metadata,
                        Vector = vector
                    });
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    _logger.LogWarning(ex, "فشل توليد الـ embedding للمقال {ArticleId}", article.Id);
                }
            }

            if (documents.Count > 0)
            {
                var indexed = await BulkIndexAsync(documents, ct);
                result.TotalIndexed += indexed;
            }

            skip += take;
        }

        sw.Stop();
        result.ElapsedMs = sw.ElapsedMilliseconds;
        return result;
    }

    private static string BuildEmbeddingText(Article article)
    {
        var title = article.Title ?? string.Empty;
        var content = article.Content ?? string.Empty;
        var combined = $"{title}\n\n{content}";

        // حماية بسيطة من النصوص الطويلة جداً لتفادي تجاوز حدود سياق النموذج
        const int maxChars = 6000;
        return combined.Length > maxChars ? combined[..maxChars] : combined;
    }

    private async Task<int> BulkIndexAsync(List<ArticleDocument> documents, CancellationToken ct)
    {
        var sb = new StringBuilder();
        foreach (var doc in documents)
        {
            var action = JsonSerializer.Serialize(new { index = new { _index = _options.IndexName, _id = doc.Id } });
            var source = JsonSerializer.Serialize(new
            {
                sourceId = doc.SourceId,
                title = doc.Title,
                content = doc.Content,
                url = doc.Url,
                hash = doc.Hash,
                metadata = doc.Metadata,
                vector = doc.Vector
            });

            sb.Append(action).Append('\n');
            sb.Append(source).Append('\n');
        }

        var response = await _client.PostBulkAsync("/_bulk", sb.ToString(), ct);
        var hasErrors = response?["errors"]?.GetValue<bool>() ?? false;
        if (hasErrors)
        {
            _logger.LogWarning("بعض عمليات الفهرسة الجماعية (Bulk) فشلت، راجع استجابة OpenSearch للتفاصيل");
        }

        return documents.Count;
    }
}
