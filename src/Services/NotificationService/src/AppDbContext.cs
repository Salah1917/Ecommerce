using Microsoft.EntityFrameworkCore;

namespace NotificationService.Api;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}
