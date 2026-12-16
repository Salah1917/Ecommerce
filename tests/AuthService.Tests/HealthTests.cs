using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuthService.Tests;

public sealed class HealthTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public HealthTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_reports_live()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_registers_database_and_redis_checks()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var options = _factory.Services
            .GetRequiredService<IOptions<HealthCheckServiceOptions>>()
            .Value;

        var readyChecks = options.Registrations
            .Where(registration => registration.Tags.Contains("ready"))
            .Select(registration => registration.Name)
            .ToList();

        Assert.Contains("auth-db", readyChecks);
        Assert.Contains("redis", readyChecks);
    }

    [Fact]
    public async Task Correlation_id_is_generated_when_absent()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(
            response.Headers.TryGetValues("X-Request-Id", out var values) &&
            values.Any(value => !string.IsNullOrWhiteSpace(value)));
    }

    [Fact]
    public async Task Client_correlation_id_is_preserved()
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation("X-Request-Id", "corr-test-123");

        var response = await client.SendAsync(request);

        Assert.Equal(
            "corr-test-123",
            Assert.Single(response.Headers.GetValues("X-Request-Id")));
    }

    [Fact]
    public async Task Validation_problem_details_carry_the_correlation_id()
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register");
        request.Headers.TryAddWithoutValidation("X-Request-Id", "corr-test-123");
        request.Content = JsonContent.Create(new
        {
            email = "weak-password@example.com",
            password = "weakpass",
            full_name = "Weak Password"
        });

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(
            "corr-test-123",
            Assert.Single(response.Headers.GetValues("X-Request-Id")));

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            "corr-test-123",
            document.RootElement.GetProperty("request_id").GetString());
        Assert.Equal(
            "corr-test-123",
            document.RootElement.GetProperty("trace_id").GetString());
        Assert.Equal(
            "auth-service",
            document.RootElement.GetProperty("service").GetString());
    }
}
