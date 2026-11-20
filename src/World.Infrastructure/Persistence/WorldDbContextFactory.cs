using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StrikeSector.World.Infrastructure.Persistence;

public sealed class WorldDbContextFactory : IDesignTimeDbContextFactory<WorldDbContext>
{
    public WorldDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__World")
            ?? "Host=localhost;Port=5432;Database=strike_sector_world;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<WorldDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new WorldDbContext(options);
    }
}
