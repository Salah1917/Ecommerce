using Ecommerce.Contracts.Events;
using MassTransit.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using SearchService.Api.Consumers;
using SearchService.Tests.Infrastructure;
using Xunit;

namespace SearchService.Tests;

public sealed class ProductIndexConsumerTests
{
    private static readonly Guid ProductId =
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task Created_event_indexes_the_product()
    {
        var index = new InMemoryProductSearchIndex();
        var harness = CreateHarness(index);

        await harness.Start();

        try
        {
            await harness.Bus.Publish(Created("Trail Runner", 1));

            Assert.True(await harness.Consumed.Any<ProductCreated>());

            var document = Assert.Single(index.Documents);

            Assert.Equal(ProductId, document.ProductId);
            Assert.Equal("Trail Runner", document.Name);
            Assert.Equal("shoes", document.CategorySlug);
            Assert.Single(document.Variants);
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Updated_event_replaces_the_document_and_stale_versions_are_ignored()
    {
        var index = new InMemoryProductSearchIndex();
        var harness = CreateHarness(index);

        await harness.Start();

        try
        {
            await harness.Bus.Publish(Created("First name", 1));
            Assert.True(await harness.Consumed.Any<ProductCreated>());

            await harness.Bus.Publish(Updated("Second name", version: 2));
            Assert.True(await harness.Consumed.Any<ProductUpdated>());

            await harness.Bus.Publish(Updated("Stale name", version: 1));
            Assert.True(await harness.Consumed.Any<ProductUpdated>(message =>
                message.Context.Message.Name == "Stale name"));

            var document = Assert.Single(index.Documents);

            Assert.Equal("Second name", document.Name);
            Assert.Equal(2, document.Version);
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Deleted_event_removes_the_document_and_ignores_stale_deletes()
    {
        var index = new InMemoryProductSearchIndex();
        var harness = CreateHarness(index);

        await harness.Start();

        try
        {
            var updatedAt = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

            await harness.Bus.Publish(Created("Trail Runner", 1, updatedAt));
            Assert.True(await harness.Consumed.Any<ProductCreated>());

            await harness.Bus.Publish(
                new ProductDeleted(ProductId, updatedAt.AddMinutes(-5)));
            Assert.True(await harness.Consumed.Any<ProductDeleted>());

            Assert.Single(index.Documents);

            await harness.Bus.Publish(
                new ProductDeleted(ProductId, updatedAt.AddMinutes(5)));
            Assert.True(await harness.Consumed.Any<ProductDeleted>(message =>
                message.Context.Message.DeletedAt == updatedAt.AddMinutes(5)));

            Assert.Empty(index.Documents);
        }
        finally
        {
            await harness.Stop();
        }
    }

    private static InMemoryTestHarness CreateHarness(
        InMemoryProductSearchIndex index)
    {
        var harness = new InMemoryTestHarness();
        harness.Consumer(() => new ProductCreatedConsumer(
            index, NullLogger<ProductCreatedConsumer>.Instance));
        harness.Consumer(() => new ProductUpdatedConsumer(
            index, NullLogger<ProductUpdatedConsumer>.Instance));
        harness.Consumer(() => new ProductDeletedConsumer(
            index, NullLogger<ProductDeletedConsumer>.Instance));

        return harness;
    }

    private static ProductCreated Created(
        string name,
        int version,
        DateTimeOffset? createdAt = null)
    {
        var timestamp = createdAt ??
                        new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        return new ProductCreated(
            ProductId,
            "trail-runner",
            name,
            "A trail shoe.",
            Guid.NewGuid(),
            "shoes",
            120m,
            ["running"],
            [new ProductVariantContract(Guid.NewGuid(), "SKU-1", "42", "Black", 120m, 5)],
            timestamp.AddMinutes(version - 1));
    }

    private static ProductUpdated Updated(string name, int version) =>
        new(
            ProductId,
            "trail-runner",
            name,
            "A trail shoe.",
            Guid.NewGuid(),
            "shoes",
            130m,
            ["running"],
            [new ProductVariantContract(Guid.NewGuid(), "SKU-1", "42", "Black", 130m, 4)],
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero)
                .AddMinutes(version),
            version);
}
