using Microsoft.EntityFrameworkCore;

namespace ProductService.Api;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}
