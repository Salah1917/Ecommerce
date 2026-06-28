using Microsoft.EntityFrameworkCore;

namespace AuthService.Api;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}
