using ArabicKnowledgeSearch.Services;
using Microsoft.AspNetCore.Mvc;

namespace ArabicKnowledgeSearch.Controllers;

[ApiController]
[Route("api/search")]
[Produces("application/json")]
public class SearchController : ControllerBase
{
    private readonly IOpenSearchSearchService _searchService;

    public SearchController(IOpenSearchSearchService searchService)
    {
        _searchService = searchService;
    }

    /// <summary>بحث نصي كلاسيكي (BM25) مع تمييز الكلمات المطابقة (highlight)</summary>
    [HttpGet("fulltext")]
    public async Task<IActionResult> FullText([FromQuery] string q, [FromQuery] int size = 10, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q)) return BadRequest(new { message = "الرجاء إدخال نص للبحث (q)" });
        return Ok(await _searchService.FullTextSearchAsync(q, size, ct));
    }

    /// <summary>بحث دلالي (Semantic / Vector Search) باستخدام embeddings من نموذج bge-m3 عبر Ollama</summary>
    [HttpGet("semantic")]
    public async Task<IActionResult> Semantic([FromQuery] string q, [FromQuery] int size = 10, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q)) return BadRequest(new { message = "الرجاء إدخال نص للبحث (q)" });
        return Ok(await _searchService.SemanticSearchAsync(q, size, ct));
    }

    /// <summary>بحث هجين يدمج البحث النصي والدلالي عبر neural-search hybrid query (يتطلب إنشاء pipeline مسبقاً)</summary>
    [HttpGet("hybrid")]
    public async Task<IActionResult> Hybrid([FromQuery] string q, [FromQuery] int size = 10, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q)) return BadRequest(new { message = "الرجاء إدخال نص للبحث (q)" });
        return Ok(await _searchService.HybridSearchAsync(q, size, ct));
    }

    /// <summary>بحث ضبابي (Fuzzy) يتحمل الأخطاء الإملائية البسيطة</summary>
    [HttpGet("fuzzy")]
    public async Task<IActionResult> Fuzzy([FromQuery] string q, [FromQuery] int size = 10, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q)) return BadRequest(new { message = "الرجاء إدخال نص للبحث (q)" });
        return Ok(await _searchService.FuzzySearchAsync(q, size, ct));
    }

    /// <summary>اقتراحات إكمال تلقائي (Autocomplete) بناءً على عنوان المقال</summary>
    [HttpGet("autocomplete")]
    public async Task<IActionResult> Autocomplete([FromQuery] string q, [FromQuery] int size = 8, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q)) return BadRequest(new { message = "الرجاء إدخال نص (q)" });
        return Ok(await _searchService.AutocompleteAsync(q, size, ct));
    }

    /// <summary>إيجاد مقالات مشابهة لمقال معين عبر More Like This</summary>
    [HttpGet("similar/{id}")]
    public async Task<IActionResult> Similar(string id, [FromQuery] int size = 10, CancellationToken ct = default)
    {
        return Ok(await _searchService.MoreLikeThisAsync(id, size, ct));
    }
}
