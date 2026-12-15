using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UserService.Api.Data;
using UserService.Api.Services;

namespace UserService.Tests.Infrastructure;

/// <summary>
/// Hosts the User API with an isolated in-memory database, an in-memory distributed
/// cache, and a fake Auth token-revocation client.
/// </summary>
public sealed class UserApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"user-tests-{Guid.NewGuid():N}";

    public FakeAuthTokenRevoker Revoker { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<UserDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<UserDbContext>>();
            services.RemoveAll<IDatabaseProvider>();

            services.AddDbContext<UserDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<IDistributedCache>();
            services.AddDistributedMemoryCache();

            services.RemoveAll<IAuthTokenRevoker>();
            services.AddSingleton<IAuthTokenRevoker>(Revoker);
        });
    }
}
