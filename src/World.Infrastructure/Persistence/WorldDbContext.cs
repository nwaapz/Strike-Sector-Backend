using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Economy;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Domain.Simulation;
using StrikeSector.World.Domain.Team;

namespace StrikeSector.World.Infrastructure.Persistence;

public sealed class WorldDbContext : DbContext
{
    public WorldDbContext(DbContextOptions<WorldDbContext> options)
        : base(options)
    {
    }

    public DbSet<WorldTile> Tiles => Set<WorldTile>();
    public DbSet<UnitClan> UnitClans => Set<UnitClan>();
    public DbSet<ClanUnit> ClanUnits => Set<ClanUnit>();
    public DbSet<ClanUnitCost> ClanUnitCosts => Set<ClanUnitCost>();
    public DbSet<WorldPlayerUnit> PlayerUnits => Set<WorldPlayerUnit>();
    public DbSet<WorldArmyUnitReservation> ArmyUnitReservations => Set<WorldArmyUnitReservation>();
    public DbSet<WorldUnitBuildOrder> UnitBuildOrders => Set<WorldUnitBuildOrder>();
    public DbSet<WorldStation> Stations => Set<WorldStation>();
    public DbSet<ScheduledEvent> ScheduledEvents => Set<ScheduledEvent>();
    public DbSet<WorldBounds> Bounds => Set<WorldBounds>();
    public DbSet<WorldPlayer> Players => Set<WorldPlayer>();
    public DbSet<WorldTerrainPaint> TerrainPaints => Set<WorldTerrainPaint>();
    public DbSet<WorldMap> WorldMaps => Set<WorldMap>();
    public DbSet<WorldMapPaint> WorldMapPaints => Set<WorldMapPaint>();
    public DbSet<WorldResourceDefinition> ResourceDefinitions => Set<WorldResourceDefinition>();
    public DbSet<WorldPlayerResource> PlayerResources => Set<WorldPlayerResource>();
    public DbSet<WorldResourceField> ResourceFields => Set<WorldResourceField>();
    public DbSet<WorldMapResourceField> WorldMapResourceFields => Set<WorldMapResourceField>();
    public DbSet<WorldSettlement> Settlements => Set<WorldSettlement>();
    public DbSet<PlayerSpawnSettings> PlayerSpawnSettings => Set<PlayerSpawnSettings>();
    public DbSet<WorldTravelSettings> TravelSettings => Set<WorldTravelSettings>();
    public DbSet<WorldGameSettings> GameSettings => Set<WorldGameSettings>();
    public DbSet<CountryPlace> CountryPlaces => Set<CountryPlace>();
    public DbSet<WorldSettlementProduction> SettlementProduction => Set<WorldSettlementProduction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UnitClan>(entity =>
        {
            entity.Property(c => c.Name).HasMaxLength(UnitClan.MaxNameLength);
            entity.HasIndex(c => c.Name).IsUnique();
        });
        modelBuilder.Entity<ClanUnit>(entity =>
        {
            entity.Property(u => u.Id).HasMaxLength(ClanUnit.MaxIdLength).ValueGeneratedNever();
            entity.Property(u => u.DisplayName).HasMaxLength(ClanUnit.MaxDisplayNameLength).IsRequired();
            entity.Property(u => u.InitialSecondsPerHex).HasPrecision(12, 2);
            entity.HasOne<UnitClan>().WithMany(c => c.Units).HasForeignKey(u => u.ClanId);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_ClanUnits_TravelTime", "\"InitialSecondsPerHex\" > 0");
                table.HasCheckConstraint("CK_ClanUnits_Movement", "\"IsAir\" OR \"IsGround\" OR \"IsWater\"");
            });
        });
        modelBuilder.Entity<ClanUnitCost>(entity =>
        {
            entity.HasKey(c => new { c.UnitId, c.ResourceDefinitionId });
            entity.Property(c => c.UnitId).HasMaxLength(ClanUnit.MaxIdLength);
            entity.HasOne<ClanUnit>().WithMany(u => u.Costs).HasForeignKey(c => c.UnitId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<WorldResourceDefinition>().WithMany().HasForeignKey(c => c.ResourceDefinitionId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("CK_ClanUnitCosts_Amount", "\"Amount\" >= 0"));
        });
        modelBuilder.Entity<WorldPlayerUnit>(entity =>
        {
            entity.HasKey(u => new { u.PlayFabId, u.UnitId });
            entity.Property(u => u.PlayFabId).HasMaxLength(64);
            entity.Property(u => u.UnitId).HasMaxLength(ClanUnit.MaxIdLength);
            entity.HasOne<WorldPlayer>().WithMany().HasForeignKey(u => u.PlayFabId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ClanUnit>().WithMany().HasForeignKey(u => u.UnitId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("CK_PlayerUnits_Amount", "\"Amount\" >= 0"));
        });
        modelBuilder.Entity<WorldArmyUnitReservation>(entity =>
        {
            entity.HasKey(u => new { u.Token, u.PlayFabId, u.UnitId });
            entity.Property(u => u.Token).HasMaxLength(32);
            entity.Property(u => u.PlayFabId).HasMaxLength(64);
            entity.Property(u => u.UnitId).HasMaxLength(ClanUnit.MaxIdLength);
            entity.HasOne<WorldPlayer>().WithMany().HasForeignKey(u => u.PlayFabId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ClanUnit>().WithMany().HasForeignKey(u => u.UnitId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable("ArmyUnitReservations");
        });
        modelBuilder.Entity<WorldUnitBuildOrder>(entity =>
        {
            entity.HasKey(o => o.OrderId);
            entity.Property(o => o.OrderId).HasMaxLength(32);
            entity.Property(o => o.PlayFabId).HasMaxLength(64);
            entity.Property(o => o.UnitId).HasMaxLength(ClanUnit.MaxIdLength);
            entity.HasOne<WorldPlayer>().WithMany().HasForeignKey(o => o.PlayFabId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ClanUnit>().WithMany().HasForeignKey(o => o.UnitId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(o => o.PlayFabId);
            entity.ToTable("UnitBuildOrders");
        });
        modelBuilder.Entity<PlayerSpawnSettings>().Property(s => s.Id).ValueGeneratedNever();
        modelBuilder.Entity<WorldTravelSettings>().Property(s => s.Id).ValueGeneratedNever();
        modelBuilder.Entity<WorldGameSettings>(entity =>
        {
            entity.Property(s => s.Id).ValueGeneratedNever();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_WorldGameSettings_BotHeadquarterInitialUnitCount",
                "\"BotHeadquarterInitialUnitCount\" >= 0"));
        });
        modelBuilder.Entity<CountryPlace>(entity =>
        {
            entity.HasKey(p => new { p.Country, p.SourceId });
            entity.Property(p => p.Country).HasMaxLength(64);
            entity.Property(p => p.Name).HasMaxLength(160);
            entity.Property(p => p.Kind).HasMaxLength(16);
            entity.HasIndex(p => new { p.Country, p.Kind });
        });
        modelBuilder.Entity<WorldSettlement>(entity =>
        {
            entity.HasIndex(s => new { s.X, s.Y }).IsUnique();
            entity.HasIndex(s => s.OwnerPlayFabId).IsUnique();
            entity.Property(s => s.Name).HasMaxLength(128);
            entity.Property(s => s.OwnerPlayFabId).HasMaxLength(64);
            entity.HasOne<WorldPlayer>().WithOne()
                .HasForeignKey<WorldSettlement>(s => s.OwnerPlayFabId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasMany(s => s.Production).WithOne()
                .HasForeignKey(p => p.SettlementId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<WorldSettlementProduction>(entity =>
        {
            entity.HasKey(p => new { p.SettlementId, p.ResourceDefinitionId });
            entity.HasOne<WorldResourceDefinition>().WithMany()
                .HasForeignKey(p => p.ResourceDefinitionId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_SettlementProduction_Amount", "\"AmountPerTick\" >= 0");
                table.HasCheckConstraint("CK_SettlementProduction_Interval", "\"IntervalSeconds\" > 0");
            });
        });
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

        modelBuilder.Entity<WorldPlayer>(entity =>
        {
            entity.HasKey(p => p.PlayFabId);
            entity.Property(p => p.PlayFabId).HasMaxLength(64);
            entity.Property(p => p.DisplayName).HasMaxLength(32);
            entity.HasIndex(p => new { p.X, p.Y }).IsUnique();
        });

        modelBuilder.Entity<WorldTerrainPaint>(entity =>
        {
            entity.HasKey(p => new { p.X, p.Y });
            entity.ToTable("TerrainPaints");
        });

        modelBuilder.Entity<WorldMap>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Name).HasMaxLength(WorldMap.MaxNameLength);
            entity.Property(m => m.NormalizedName).HasMaxLength(WorldMap.MaxNameLength);
            entity.Property(m => m.GeoId).HasMaxLength(WorldGeo.MaxIdLength);
            entity.Property(m => m.WorldState).HasColumnType("jsonb");
            entity.HasIndex(m => m.NormalizedName).IsUnique();
            entity.HasMany(m => m.Paints)
                .WithOne(p => p.Map)
                .HasForeignKey(p => p.MapId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(m => m.ResourceFields)
                .WithOne(f => f.Map)
                .HasForeignKey(f => f.MapId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable("WorldMaps");
        });

        modelBuilder.Entity<WorldMapPaint>(entity =>
        {
            entity.HasKey(p => new { p.MapId, p.X, p.Y });
            entity.ToTable("WorldMapPaints");
        });

        modelBuilder.Entity<WorldBounds>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.GeoId).HasMaxLength(WorldGeo.MaxIdLength);
            entity.HasData(new WorldBounds
            {
                Id = WorldBounds.SingletonId,
                MinX = WorldBounds.DefaultMin,
                MinY = WorldBounds.DefaultMin,
                MaxX = WorldBounds.DefaultMax,
                MaxY = WorldBounds.DefaultMax,
                StretchX = WorldBounds.DefaultStretch,
                StretchY = WorldBounds.DefaultStretch,
                GeoId = WorldGeo.DefaultId,
                InlandWater = true,
                OutsideBlack = false
            });
        });

        modelBuilder.Entity<WorldResourceDefinition>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Name).HasMaxLength(WorldResourceDefinition.MaxNameLength);
            entity.Property(r => r.IconPath).HasMaxLength(WorldResourceDefinition.MaxIconPathLength);
            entity.HasIndex(r => r.Name).IsUnique();
            entity.HasIndex(r => r.PaintDigit)
                .IsUnique()
                .HasFilter("\"PaintDigit\" IS NOT NULL");
            entity.Property(r => r.ProductionIntervalSeconds).HasDefaultValue(0);
            entity.Property(r => r.ProductionAmountPerTick).HasDefaultValue(1);
            entity.Property(r => r.ProductionMinimumAmountPerTick).HasDefaultValue(1);
            entity.Property(r => r.ProductionMaximumAmountPerTick).HasDefaultValue(1);
            entity.ToTable("ResourceDefinitions");
        });

        modelBuilder.Entity<WorldResourceField>(entity =>
        {
            entity.HasKey(f => new { f.X, f.Y });
            entity.HasOne<WorldResourceDefinition>()
                .WithMany()
                .HasForeignKey(f => f.ResourceDefinitionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable("ResourceFields");
        });

        modelBuilder.Entity<WorldMapResourceField>(entity =>
        {
            entity.HasKey(f => new { f.MapId, f.X, f.Y });
            entity.HasOne<WorldResourceDefinition>()
                .WithMany()
                .HasForeignKey(f => f.ResourceDefinitionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable("WorldMapResourceFields");
        });

        modelBuilder.Entity<WorldPlayerResource>(entity =>
        {
            entity.HasKey(r => new { r.PlayFabId, r.ResourceDefinitionId });
            entity.Property(r => r.PlayFabId).HasMaxLength(64);
            entity.HasOne<WorldPlayer>()
                .WithMany()
                .HasForeignKey(r => r.PlayFabId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<WorldResourceDefinition>()
                .WithMany()
                .HasForeignKey(r => r.ResourceDefinitionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable("PlayerResources");
        });

        modelBuilder.Entity<ScheduledEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ProcessedAt, e.CompletesAt });
            entity.Property(e => e.PayloadJson).HasColumnType("jsonb");
        });
    }
}
