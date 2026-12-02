using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using MDMS.Application.Services;
var builder = WebApplication.CreateBuilder(args);

// Register API controllers
builder.Services.AddControllers();

// Configure OpenAPI
builder.Services.AddOpenApi();

// PostgreSQL database connection
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string is missing.");

builder.Services.AddDbContext<MdmsDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddScoped<CurrentUserService>();

// Register Application services and repositories here later

var app = builder.Build();

// Configure development environment
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// HTTPS
app.UseHttpsRedirection();

// Map API controllers
app.MapControllers();

app.Run();