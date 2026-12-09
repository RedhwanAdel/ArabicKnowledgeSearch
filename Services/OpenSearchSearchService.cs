using System.Diagnostics;
using ArabicKnowledgeSearch.Models;
using ArabicKnowledgeSearch.Options;
using Microsoft.Extensions.Options;

namespace ArabicKnowledgeSearch.Services;

public interface IOpenSearchSearchService
{
    Task<SearchResponseDto> FullTextSearchAsync(string query, int size, CancellationToken ct = default);
    Task<SearchResponseDto> SemanticSearchAsync(string query, int size, CancellationToken ct = default);
    Task<SearchResponseDto> HybridSearchAsync(string query, int size, CancellationToken ct = default);
    Task<SearchResponseDto> FuzzySearchAsync(string query, int size, CancellationToken ct = default);
    Task<SearchResponseDto> AutocompleteAsync(string prefix, int size, CancellationToken ct = default);
    Task<SearchResponseDto> MoreLikeThisAsync(string id, int size, CancellationToken ct = default);
}

public class OpenSearchSearchService : IOpenSearchSearchService
{
    private readonly OpenSearchRestClient _client;
    private readonly IEmbeddingService _embeddingService;
    private readonly OpenSearchOptions _options;

    public OpenSearchSearchService(OpenSearchRestClient client, IEmbeddingService embeddingService, IOptions<OpenSearchOptions> options)
    {
        _client = client;
        _embeddingService = embeddingService;
        _options = options.Value;
    }

    /// <summary>بحث نصي كلاسيكي BM25 مع تمييز (highlight) الكلمات المطابقة</summary>
    public async Task<SearchResponseDto> FullTextSearchAsync(string query, int size, CancellationToken ct = default)
    {
        var body = new
        {
            size,
            query = new
            {
                multi_match = new
                {
                    query,
                    fields = new[] { "title^2", "content" },
                    type = "best_fields"
                }
            },
            highlight = new
            {
                fields = new Dictionary<string, object>
                {
                    ["title"] = new { },
                    ["content"] = new { fragment_size = 150, number_of_fragments = 2 }
                }
            }
        };

        return await ExecuteSearchAsync("fulltext", query, body, ct);
    }

    /// <summary>بحث دلالي (Vector / kNN Search) عبر متجه السؤال المولّد من bge-m3</summary>
    public async Task<SearchResponseDto> SemanticSearchAsync(string query, int size, CancellationToken ct = default)
    {
        var vector = await _embeddingService.GetEmbeddingAsync(query, ct);

        var body = new
        {
            size,
            query = new
            {
                knn = new Dictionary<string, object>
                {
                    ["vector"] = new { vector, k = size }
                }
            }
        };

        return await ExecuteSearchAsync("semantic", query, body, ct);
    }

    /// <summary>بحث هجين عبر neural-search hybrid query (يتطلب إنشاء search pipeline مسبقاً)</summary>
    public async Task<SearchResponseDto> HybridSearchAsync(string query, int size, CancellationToken ct = default)
    {
        var vector = await _embeddingService.GetEmbeddingAsync(query, ct);

        var body = new
        {
            size,
            query = new
            {
                hybrid = new
                {
                    queries = new object[]
                    {
                        new
                        {
                            multi_match = new
                            {
                                query,
                                fields = new[] { "title^2", "content" }
                            }
                        },
                        new
                        {
                            knn = new Dictionary<string, object>
                            {
                                ["vector"] = new { vector, k = size }
                            }
                        }
                    }
                }
            }
        };

        var path = $"/{_options.IndexName}/_search?search_pipeline={_options.PipelineName}";
        return await ExecuteSearchAsync("hybrid", query, body, ct, overridePath: path);
    }

    /// <summary>بحث ضبابي (Fuzzy) يتحمل الأخطاء الإملائية البسيطة</summary>
    public async Task<SearchResponseDto> FuzzySearchAsync(string query, int size, CancellationToken ct = default)
    {
        var body = new
        {
            size,
            query = new
            {
                multi_match = new
                {
                    query,
                    fields = new[] { "title^2", "content" },
                    fuzziness = "AUTO"
                }
            }
        };

        return await ExecuteSearchAsync("fuzzy", query, body, ct);
    }

    /// <summary>اقتراحات إكمال تلقائي بناءً على عنوان المقال</summary>
    public async Task<SearchResponseDto> AutocompleteAsync(string prefix, int size, CancellationToken ct = default)
    {
        var body = new
        {
            size,
            query = new
            {
                match_bool_prefix = new Dictionary<string, object>
                {
                    ["title"] = prefix
                }
            }
        };

        return await ExecuteSearchAsync("autocomplete", prefix, body, ct);
    }

    /// <summary>إيجاد مقالات مشابهة لمقال معين عبر More Like This</summary>
    public async Task<SearchResponseDto> MoreLikeThisAsync(string id, int size, CancellationToken ct = default)
    {
        var body = new
        {
            size,
            query = new
            {
                more_like_this = new
                {
                    fields = new[] { "title", "content" },
                    like = new object[]
                    {
                        new { _index = _options.IndexName, _id = id }
                    },
                    min_term_freq = 1,
                    min_doc_freq = 1
                }
            }
        };

        return await ExecuteSearchAsync("similar", id, body, ct);
    }

    private async Task<SearchResponseDto> ExecuteSearchAsync(
        string queryType, string query, object body, CancellationToken ct, string? overridePath = null)
    {
        var sw = Stopwatch.StartNew();
        var path = overridePath ?? $"/{_options.IndexName}/_search";
        var response = await _client.PostAsync(path, body, ct);
        sw.Stop();

        var result = new SearchResponseDto
        {
            QueryType = queryType,
            Query = query,
            TookMs = sw.ElapsedMilliseconds
        };

        var hitsNode = response?["hits"];
        if (hitsNode is null) return result;

        result.Total = hitsNode["total"]?["value"]?.GetValue<int>() ?? 0;

        var hitsArray = hitsNode["hits"]?.AsArray();
        if (hitsArray is null) return result;

        foreach (var hit in hitsArray)
        {
            if (hit is null) continue;
            var source = hit["_source"];

            var dto = new SearchHitDto
            {
                Id = hit["_id"]?.GetValue<string>() ?? string.Empty,
                Score = hit["_score"]?.GetValue<double>() ?? 0,
                Title = source?["title"]?.GetValue<string>(),
                Content = source?["content"]?.GetValue<string>(),
                Url = source?["url"]?.GetValue<string>(),
                SourceId = source?["sourceId"]?.GetValue<string>()
            };

            var highlight = hit["highlight"];
            if (highlight is not null)
            {
                var list = new List<string>();
                foreach (var field in highlight.AsObject())
                {
                    if (field.Value is null) continue;
                    foreach (var fragment in field.Value.AsArray())
                    {
                        if (fragment is not null)
                            list.Add(fragment.GetValue<string>());
                    }
                }
                dto.Highlights = list;
            }

            result.Hits.Add(dto);
        }

        return result;
    }
}
