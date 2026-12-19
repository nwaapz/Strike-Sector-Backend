using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Api.Auth;
using StrikeSector.World.Api.Hubs;
using StrikeSector.World.Infrastructure;
using StrikeSector.World.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AdminOptions>(builder.Configuration.GetSection(AdminOptions.SectionName));
builder.Services.AddControllers();
builder.Services.AddHttpClient("CountryDownload", client => { client.Timeout = TimeSpan.FromMinutes(30); client.DefaultRequestHeaders.UserAgent.ParseAdd("StrikeSectorWorld/1.0"); });
builder.Services.AddHttpClient("GeoPlaces", client =>
{
    client.BaseAddress = new Uri("https://overpass-api.de/");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("StrikeSectorWorld/1.0 admin-map");
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", AdminAuthenticationDefaults.Policy);
    options.Conventions.AllowAnonymousToPage("/Admin/Login");
});
builder.Services.AddOpenApi();
builder.Services.AddSignalR().AddHubOptions<MapHub>(options =>
{
    options.KeepAliveInterval = TimeSpan.FromSeconds(5);
});
builder.Services.AddSingleton<StrikeSector.World.Api.Hosted.ArmyMovementService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<StrikeSector.World.Api.Hosted.ArmyMovementService>());
builder.Services.AddWorldInfrastructure(builder.Configuration);
builder.Services.AddHostedService<StrikeSector.World.Api.Hosted.WorldResourceProductionHostedService>();
builder.Services.AddAuthentication(PlayFabAuthenticationDefaults.AuthenticationScheme)
    .AddScheme<AuthenticationSchemeOptions, PlayFabAuthenticationHandler>(
        PlayFabAuthenticationDefaults.AuthenticationScheme,
        _ => { })
    .AddCookie(AdminAuthenticationDefaults.Scheme, options =>
    {
        options.LoginPath = "/admin/login";
        options.Cookie.Name = "WorldAdmin";
        options.Cookie.HttpOnly = true;
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AdminAuthenticationDefaults.Policy, policy =>
        policy.AddAuthenticationSchemes(AdminAuthenticationDefaults.Scheme)
            .RequireAuthenticatedUser());
});
builder.Services.AddCors(options =>
{
    options.AddPolicy("Unity", policy =>
        policy.AllowAnyHeader()
            .AllowAnyMethod()
            .SetIsOriginAllowed(_ => true)
            .AllowCredentials());
});

var app = builder.Build();

if (string.Equals(app.Configuration["Database:ApplyMigrations"], "true", StringComparison.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<WorldDbContext>();
    db.Database.Migrate();
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseStaticFiles();
app.UseCors("Unity");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapRazorPages();
app.MapHub<MapHub>("/hubs/map");
app.Run();
