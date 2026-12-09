using Microsoft.EntityFrameworkCore;
using MDMS.Application.Options;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Services;
using MDMS.Worker;

var builder = Host.CreateApplicationBuilder(args);

// Same provider switch as the API: Database:Provider = Local | Neon.
var provider = builder.Configuration["Database:Provider"] ?? "Neon";

var connectionName = provider.ToLowerInvariant() switch
{
    "local" => "LocalConnection",
    "neon" => "DefaultConnection",
    _ => throw new InvalidOperationException(
        $"Unknown database provider: {provider}")
};

var connectionString =
    builder.Configuration.GetConnectionString(connectionName);

if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        $"Connection string '{connectionName}' is missing.");

builder.Services.AddDbContext<MdmsDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.Configure<RabbitMqOptions>(
    builder.Configuration.GetSection(RabbitMqOptions.Section));
builder.Services.Configure<WorkerOptions>(
    builder.Configuration.GetSection(WorkerOptions.Section));

builder.Services.AddScoped<SimulatedMeterCommandHandler>();
builder.Services.AddScoped<MeterCommandProcessor>();

builder.Services.AddHostedService<MeterCommandConsumer>();

builder.Build().Run();
