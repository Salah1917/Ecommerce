using Microsoft.EntityFrameworkCore;

namespace PaymentService.Api;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}
