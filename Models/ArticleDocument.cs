namespace ArabicKnowledgeSearch.Models;

/// <summary>
/// تمثل الوثيقة كما تُخزَّن وتُفهرَس في OpenSearch، وتتضمن حقل المتجه (embedding)
/// الناتج عن نموذج bge-m3 عبر Ollama لاستخدامه في البحث الدلالي/الهجين.
/// </summary>
public class ArticleDocument
{
    public string Id { get; set; } = default!;
    public string? SourceId { get; set; }
    public string? Title { get; set; }
    public string? Content { get; set; }
    public string? Url { get; set; }
    public string? Hash { get; set; }
    public string? Metadata { get; set; }
    public float[]? Vector { get; set; }
}
