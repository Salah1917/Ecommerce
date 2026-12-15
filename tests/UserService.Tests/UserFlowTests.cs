using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UserService.Api.Data;
using UserService.Tests.Infrastructure;
using Xunit;

namespace UserService.Tests;

public sealed class UserFlowTests : IClassFixture<UserApiFactory>
{
    private readonly UserApiFactory _factory;

    public UserFlowTests(UserApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_me_requires_authentication()
    {
        var client = new UserTestClient(_factory);

        var response = await client.GetAsync("/api/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_me_provisions_profile_from_token()
    {
        var client = new UserTestClient(_factory);
        var userId = Guid.NewGuid();

        var response = await client.GetAsync("/api/users/me", userId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.ReadAsync<ProfileBody>();
        Assert.Equal(userId, profile!.Id);
        Assert.Equal($"user-{userId:N}@example.com", profile.Email);
        Assert.Equal("Test User", profile.FullName);
        Assert.Equal("customer", profile.Role);
        Assert.Equal("active", profile.Status);
        Assert.Empty(profile.Addresses);
    }

    [Fact]
    public async Task Update_me_updates_profile_fields()
    {
        var client = new UserTestClient(_factory);
        var userId = Guid.NewGuid();

        var response = await client.PutAsync(
            "/api/users/me",
            new
            {
                full_name = "Grace Hopper",
                phone = "+15551234567",
                avatar_url = "https://cdn.example.com/avatar.png"
            },
            userId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.ReadAsync<ProfileBody>();
        Assert.Equal("Grace Hopper", profile!.FullName);
        Assert.Equal("+15551234567", profile.Phone);
        Assert.Equal("https://cdn.example.com/avatar.png", profile.AvatarUrl);
    }

    [Fact]
    public async Task Update_me_rejects_email_change()
    {
        var client = new UserTestClient(_factory);

        var response = await client.PutAsync(
            "/api/users/me",
            new { email = "new@example.com" },
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Update_me_rejects_invalid_phone()
    {
        var client = new UserTestClient(_factory);

        var response = await client.PutAsync(
            "/api/users/me",
            new { phone = "not-a-phone" },
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Create_address_returns_created_and_is_visible_on_profile()
    {
        var client = new UserTestClient(_factory);
        var userId = Guid.NewGuid();

        var response = await client.PostAsync(
            "/api/users/me/addresses", SampleAddress(isDefault: true), userId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var address = await response.ReadAsync<AddressBody>();
        Assert.True(address!.IsDefault);

        var profile = await (await client.GetAsync("/api/users/me", userId))
            .ReadAsync<ProfileBody>();

        var stored = Assert.Single(profile!.Addresses);
        Assert.Equal(address.Id, stored.Id);
        Assert.True(stored.IsDefault);
    }

    [Fact]
    public async Task Addresses_are_limited_to_five()
    {
        var client = new UserTestClient(_factory);
        var userId = Guid.NewGuid();

        for (var index = 0; index < 5; index++)
        {
            var created = await client.PostAsync(
                "/api/users/me/addresses",
                SampleAddress(isDefault: false, label: $"Address {index}"),
                userId);

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        var sixth = await client.PostAsync(
            "/api/users/me/addresses", SampleAddress(isDefault: false), userId);

        Assert.Equal(HttpStatusCode.Conflict, sixth.StatusCode);
    }

    [Fact]
    public async Task Only_one_address_is_default()
    {
        var client = new UserTestClient(_factory);
        var userId = Guid.NewGuid();

        var first = await (await client.PostAsync(
                "/api/users/me/addresses",
                SampleAddress(isDefault: true, label: "First"),
                userId))
            .ReadAsync<AddressBody>();

        var second = await (await client.PostAsync(
                "/api/users/me/addresses",
                SampleAddress(isDefault: true, label: "Second"),
                userId))
            .ReadAsync<AddressBody>();

        var profile = await (await client.GetAsync("/api/users/me", userId))
            .ReadAsync<ProfileBody>();

        var defaults = profile!.Addresses.Where(address => address.IsDefault).ToList();
        Assert.Single(defaults);
        Assert.Equal(second!.Id, defaults[0].Id);

        var updated = await client.PutAsync(
            $"/api/users/me/addresses/{first!.Id}",
            SampleAddress(isDefault: true, label: "First"),
            userId);

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var nextProfile = await (await client.GetAsync("/api/users/me", userId))
            .ReadAsync<ProfileBody>();

        var nextDefaults = nextProfile!.Addresses
            .Where(address => address.IsDefault)
            .ToList();

        Assert.Single(nextDefaults);
        Assert.Equal(first.Id, nextDefaults[0].Id);
    }

    [Fact]
    public async Task Cannot_delete_default_or_another_users_address()
    {
        var client = new UserTestClient(_factory);
        var ownerId = Guid.NewGuid();
        var otherId = Guid.NewGuid();

        var defaultAddress = await (await client.PostAsync(
                "/api/users/me/addresses",
                SampleAddress(isDefault: true),
                ownerId))
            .ReadAsync<AddressBody>();

        var deleteDefault = await client.DeleteAsync(
            $"/api/users/me/addresses/{defaultAddress!.Id}", ownerId);
        Assert.Equal(HttpStatusCode.Conflict, deleteDefault.StatusCode);

        var secondary = await (await client.PostAsync(
                "/api/users/me/addresses",
                SampleAddress(isDefault: false),
                ownerId))
            .ReadAsync<AddressBody>();

        var foreignDelete = await client.DeleteAsync(
            $"/api/users/me/addresses/{secondary!.Id}", otherId);
        Assert.Equal(HttpStatusCode.Forbidden, foreignDelete.StatusCode);

        var foreignUpdate = await client.PutAsync(
            $"/api/users/me/addresses/{secondary.Id}",
            SampleAddress(isDefault: false),
            otherId);
        Assert.Equal(HttpStatusCode.Forbidden, foreignUpdate.StatusCode);

        var ownDelete = await client.DeleteAsync(
            $"/api/users/me/addresses/{secondary.Id}", ownerId);
        Assert.Equal(HttpStatusCode.NoContent, ownDelete.StatusCode);
    }

    [Fact]
    public async Task Admin_list_filters_and_paginates()
    {
        var client = new UserTestClient(_factory);
        var adminId = Guid.NewGuid();

        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/users/me", firstId)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/users/me", secondId)).StatusCode);

        var all = await (await client.GetAsync("/api/admin/users?page=1&per_page=100", adminId, "admin"))
            .ReadAsync<PagedBody>();

        Assert.True(all!.Total >= 2);
        Assert.Equal(100, all.PerPage);

        var paged = await (await client.GetAsync("/api/admin/users?page=1&per_page=1", adminId, "admin"))
            .ReadAsync<PagedBody>();

        Assert.Single(paged!.Items);
        Assert.Equal(1, paged.Page);

        var filtered = await (await client.GetAsync(
                $"/api/admin/users?search={firstId:N}", adminId, "admin"))
            .ReadAsync<PagedBody>();

        Assert.Contains(filtered!.Items, item => item.Id == firstId);

        var forbidden = await client.GetAsync("/api/admin/users", adminId, "customer");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Admin_ban_revokes_sessions_and_writes_audit_log()
    {
        var client = new UserTestClient(_factory);
        var adminId = Guid.NewGuid();
        var targetId = Guid.NewGuid();

        await client.GetAsync("/api/users/me", targetId);

        var response = await client.PutAsync(
            $"/api/admin/users/{targetId}/status",
            new { status = "banned" },
            adminId,
            "admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var banned = await response.ReadAsync<AdminUserBody>();
        Assert.Equal("banned", banned!.Status);
        Assert.Contains(targetId, _factory.Revoker.RevokedUsers);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UserDbContext>();

        var audit = await db.AuditLogs
            .SingleAsync(log => log.UserId == targetId && log.ActorId == adminId);

        Assert.Equal("user.status_changed", audit.Action);
        Assert.Contains("banned", audit.Details);
    }

    [Fact]
    public async Task Admin_status_change_fails_when_auth_revocation_fails()
    {
        var client = new UserTestClient(_factory);
        var adminId = Guid.NewGuid();
        var targetId = Guid.NewGuid();

        await client.GetAsync("/api/users/me", targetId);
        _factory.Revoker.Fail = true;

        try
        {
            var response = await client.PutAsync(
                $"/api/admin/users/{targetId}/status",
                new { status = "banned" },
                adminId,
                "admin");

            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        }
        finally
        {
            _factory.Revoker.Fail = false;
        }

        var profile = await (await client.GetAsync("/api/users/me", targetId))
            .ReadAsync<ProfileBody>();

        Assert.NotEqual("banned", profile!.Status);
    }

    [Fact]
    public async Task Internal_address_lookup_requires_api_key()
    {
        var client = new UserTestClient(_factory);
        var userId = Guid.NewGuid();

        var address = await (await client.PostAsync(
                "/api/users/me/addresses",
                SampleAddress(isDefault: true),
                userId))
            .ReadAsync<AddressBody>();

        var url = $"/api/internal/users/{userId}/addresses/{address!.Id}";

        var unauthorized = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var wrongKey = await client.GetAsync(url, internalApiKey: "wrong-key");
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKey.StatusCode);

        var found = await client.GetAsync(url, internalApiKey: UserTestClient.InternalApiKey);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);

        var body = await found.ReadAsync<AddressBody>();
        Assert.Equal(address.Id, body!.Id);

        var otherUser = await client.GetAsync(
            $"/api/internal/users/{Guid.NewGuid()}/addresses/{address.Id}",
            internalApiKey: UserTestClient.InternalApiKey);
        Assert.Equal(HttpStatusCode.NotFound, otherUser.StatusCode);
    }

    private static object SampleAddress(bool isDefault, string label = "Home") => new
    {
        label,
        street = "1 Market Street",
        city = "San Francisco",
        state = "CA",
        zip = "94105",
        country = "US",
        is_default = isDefault
    };
}
