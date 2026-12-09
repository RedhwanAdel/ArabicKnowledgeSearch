namespace ArabicKnowledgeSearch.Models;

/// <summary>
/// يطابق هيكل جدول dbo.Articles في قاعدة بيانات ArabicKnowledge
/// </summary>
public class Article
{
    public int Id { get; set; }
    public string? SourceId { get; set; }
    public string? Title { get; set; }
    public string? Content { get; set; }
    public string? Url { get; set; }
    public string? Hash { get; set; }
    public string? Metadata { get; set; }
}
