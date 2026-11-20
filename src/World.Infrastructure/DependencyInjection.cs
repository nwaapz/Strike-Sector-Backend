using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Domain.Simulation;
using StrikeSector.World.Infrastructure.Auth;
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

        services.AddDbContext<WorldDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IPlayFabTokenValidator, StubPlayFabTokenValidator>();
        services.AddScoped<IDueEventProcessor, DueEventProcessor>();
        return services;
    }
}
