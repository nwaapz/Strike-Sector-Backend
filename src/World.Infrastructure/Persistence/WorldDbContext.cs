using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Domain.Simulation;

namespace StrikeSector.World.Infrastructure.Persistence;

public sealed class WorldDbContext : DbContext
{
    public WorldDbContext(DbContextOptions<WorldDbContext> options)
        : base(options)
    {
    }

    public DbSet<WorldTile> Tiles => Set<WorldTile>();
    public DbSet<WorldStation> Stations => Set<WorldStation>();
    public DbSet<ScheduledEvent> ScheduledEvents => Set<ScheduledEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WorldTile>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => new { t.X, t.Y }).IsUnique();
            entity.HasOne(t => t.Station)
                .WithOne(s => s.Tile)
                .HasForeignKey<WorldStation>(s => s.TileId);
        });

        modelBuilder.Entity<WorldStation>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.PlayerId).HasMaxLength(64);
        });

        modelBuilder.Entity<ScheduledEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ProcessedAt, e.CompletesAt });
            entity.Property(e => e.PayloadJson).HasColumnType("jsonb");
        });
    }
}
