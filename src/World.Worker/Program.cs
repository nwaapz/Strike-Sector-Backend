using StrikeSector.World.Infrastructure;
using StrikeSector.World.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWorldInfrastructure(builder.Configuration);
builder.Services.AddHostedService<WorldTickWorker>();

var host = builder.Build();
host.Run();
