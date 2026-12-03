using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Repositories;
using MDMS.Application.Interfaces;
using MDMS.Application.Services;

var builder = WebApplication.CreateBuilder(args);

// Register API controllers, OpenAPI, and structured error responses.
builder.Services.AddControllers();

builder.Services.AddOpenApi();

builder.Services.AddProblemDetails();

// Choose the PostgreSQL connection for the configured database provider.

var databaseProvider =
    builder.Configuration["Database:Provider"]
    ?? "Neon";

var connectionName = databaseProvider.ToLowerInvariant() switch
{
    "local" => "LocalConnection",
    "neon" => "DefaultConnection",

    _ => throw new InvalidOperationException(
        $"Unknown database provider: {databaseProvider}")
};

var connectionString = builder.Configuration
    .GetConnectionString(connectionName);

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"Connection string '{connectionName}' is missing.");
}

builder.Services.AddDbContext<MdmsDbContext>(options =>
    options.UseNpgsql(connectionString));

Console.WriteLine(
    $"MDMS Database Provider: {databaseProvider}");

// Register the read service and its repository.
builder.Services.AddScoped<
    IReadRepository, ReadRepository>();

builder.Services.AddScoped<ReadService>();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});

var app = builder.Build();

// Enable centralized exception handling and response compression.
app.UseExceptionHandler();
app.UseResponseCompression();

// Expose OpenAPI and prepare the database in development.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<MdmsDbContext>();

    await db.Database.MigrateAsync();

    await DbSeeder.SeedAsync(db);
}

app.MapControllers();

app.Run();