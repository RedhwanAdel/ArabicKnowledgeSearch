using ArabicKnowledgeSearch.Services;
using Microsoft.AspNetCore.Mvc;

namespace ArabicKnowledgeSearch.Controllers;

[ApiController]
[Route("api/index")]
[Produces("application/json")]
public class IndexController : ControllerBase
{
    private readonly IOpenSearchIndexService _indexService;

    public IndexController(IOpenSearchIndexService indexService)
    {
        _indexService = indexService;
    }

    /// <summary>إنشاء الفهرس في OpenSearch مع mapping مناسب للنصوص العربية (arabic analyzer) وحقل المتجه (knn_vector)</summary>
    [HttpPost("create")]
    public async Task<IActionResult> CreateIndex([FromQuery] bool recreate = false, CancellationToken ct = default)
    {
        await _indexService.CreateIndexAsync(recreate, ct);
        return Ok(new { message = "تم إنشاء الفهرس بنجاح" });
    }

    /// <summary>حذف الفهرس بالكامل من OpenSearch</summary>
    [HttpDelete]
    public async Task<IActionResult> DeleteIndex(CancellationToken ct = default)
    {
        await _indexService.DeleteIndexAsync(ct);
        return Ok(new { message = "تم حذف الفهرس بنجاح" });
    }

    /// <summary>إنشاء search pipeline لدمج نتائج البحث النصي والدلالي في البحث الهجين (Hybrid Search)</summary>
    [HttpPost("pipeline")]
    public async Task<IActionResult> CreatePipeline(
        [FromQuery] double textWeight = 0.3,
        [FromQuery] double vectorWeight = 0.7,
        CancellationToken ct = default)
    {
        await _indexService.CreateHybridPipelineAsync(textWeight, vectorWeight, ct);
        return Ok(new { message = "تم إنشاء search pipeline بنجاح", textWeight, vectorWeight });
    }

    /// <summary>مزامنة البيانات من SQL Server (dbo.Articles) إلى OpenSearch مع توليد الـ embeddings عبر Ollama (bge-m3)</summary>
    [HttpPost("sync")]
    public async Task<IActionResult> Sync(
        [FromQuery] int batchSize = 25,
        [FromQuery] int? maxRecords = null,
        CancellationToken ct = default)
    {
        var result = await _indexService.SyncFromSqlAsync(batchSize, maxRecords, ct);
        return Ok(result);
    }

    /// <summary>حالة الفهرس الحالية: هل هو موجود؟ عدد الوثائق؟ الحالة الصحية للعنقود؟</summary>
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct = default)
    {
        var result = await _indexService.GetStatusAsync(ct);
        return Ok(result);
    }
}
