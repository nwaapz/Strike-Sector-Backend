using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Domain.Simulation;
using StrikeSector.World.Infrastructure.Auth;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Map;
using StrikeSector.World.Infrastructure.Persistence;
using StrikeSector.World.Infrastructure.Simulation;

namespace StrikeSector.World.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddWorldInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("World")
            ?? throw new InvalidOperationException("Connection string 'World' is not configured.");
        var redisConnection = configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException("Connection string 'Redis' is not configured.");

        services.Configure<PlayFabOptions>(configuration.GetSection(PlayFabOptions.SectionName));
        services.AddMemoryCache();
        services.AddHttpClient<IPlayFabTokenValidator, PlayFabSessionTicketValidator>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<PlayFabOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.TitleId))
                client.BaseAddress = new Uri($"https://{options.TitleId}.playfabapi.com/");
            if (!string.IsNullOrWhiteSpace(options.SecretKey))
                client.DefaultRequestHeaders.TryAddWithoutValidation("X-SecretKey", options.SecretKey);
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(redisConnection);
            options.AbortOnConnectFail = true;
            return ConnectionMultiplexer.Connect(options);
        });
        services.AddSingleton<WorldCache>();

        services.AddDbContext<WorldDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<WorldBoundsService>();
        services.AddScoped<WorldTerrainPaintService>();
        services.AddScoped<WorldMapCatalogService>();
        services.AddScoped<WorldPlayerService>();
        services.AddScoped<WorldSnapshotService>();
        services.AddScoped<WorldResourceDefinitionService>();
        services.AddScoped<WorldResourceFieldService>();
        services.AddScoped<CountryPlaceImporter>();
        services.AddScoped<WorldResourceProductionProcessor>();
        services.AddScoped<IDueEventProcessor, DueEventProcessor>();
        return services;
    }
}
