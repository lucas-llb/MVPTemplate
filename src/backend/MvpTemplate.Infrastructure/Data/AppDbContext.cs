using Microsoft.EntityFrameworkCore;

namespace MvpTemplate.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // DbSets will be added as domain entities are created
}
