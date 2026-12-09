namespace ArabicKnowledgeSearch.Models;

public class SearchHitDto
{
    public string Id { get; set; } = default!;
    public double Score { get; set; }
    public string? Title { get; set; }
    public string? Content { get; set; }
    public string? Url { get; set; }
    public string? SourceId { get; set; }
    public List<string>? Highlights { get; set; }
}

public class SearchResponseDto
{
    public string QueryType { get; set; } = default!;
    public string Query { get; set; } = default!;
    public int Total { get; set; }
    public long TookMs { get; set; }
    public List<SearchHitDto> Hits { get; set; } = new();
}

public class SyncResultDto
{
    public int TotalRead { get; set; }
    public int TotalIndexed { get; set; }
    public int Failed { get; set; }
    public long ElapsedMs { get; set; }
}

public class IndexStatusDto
{
    public bool Exists { get; set; }
    public long? DocumentCount { get; set; }
    public string? Health { get; set; }
}
