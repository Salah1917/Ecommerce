namespace SearchService.Api.Options;

public sealed class ElasticsearchOptions
{
    public const string SectionName = "Elasticsearch";

    public string Url { get; set; } = "http://localhost:9200";

    /// <summary>Alias used for every read and write.</summary>
    public string ProductsIndex { get; set; } = "products";
}
