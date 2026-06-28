using Microsoft.EntityFrameworkCore;

namespace OrderService.Api;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}
