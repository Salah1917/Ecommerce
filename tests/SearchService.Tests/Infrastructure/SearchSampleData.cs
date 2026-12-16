using SearchService.Api.Models;

namespace SearchService.Tests.Infrastructure;

public static class SearchSampleData
{
    public static ProductSearchDocument Document(
        string name,
        string slug,
        string category,
        decimal price,
        params string[] tags) =>
        new()
        {
            ProductId = Guid.NewGuid(),
            Slug = slug,
            Name = name,
            Description = $"{name} built for everyday use.",
            CategoryId = Guid.NewGuid(),
            CategorySlug = category,
            Price = price,
            Tags = tags.ToList(),
            Variants =
            [
                new SearchVariant
                {
                    VariantId = Guid.NewGuid(),
                    Sku = $"{slug}-default",
                    Price = price,
                    Stock = 10
                }
            ],
            Version = 1,
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
                .AddDays(name.Length % 30),
            UpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };
}
