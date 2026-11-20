using StrikeSector.World.Api.Hubs;
using StrikeSector.World.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddWorldInfrastructure(builder.Configuration);
builder.Services.AddCors(options =>
{
    options.AddPolicy("Unity", policy =>
        policy.AllowAnyHeader()
            .AllowAnyMethod()
            .SetIsOriginAllowed(_ => true)
            .AllowCredentials());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseCors("Unity");
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.MapHub<MapHub>("/hubs/map");
app.Run();
