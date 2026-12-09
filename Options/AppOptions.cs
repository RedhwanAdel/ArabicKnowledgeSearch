namespace ArabicKnowledgeSearch.Options;

public class OpenSearchOptions
{
    public string Uri { get; set; } = "http://localhost:9200";
    public string IndexName { get; set; } = "arabic_articles";
    public string PipelineName { get; set; } = "hybrid-search-pipeline";
}

public class OllamaOptions
{
    public string Uri { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "bge-m3:latest";
    public int EmbeddingDimension { get; set; } = 1024;
}
