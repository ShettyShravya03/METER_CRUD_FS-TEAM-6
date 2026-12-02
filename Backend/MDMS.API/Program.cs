
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using MDMS.Application.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string is missing.");

builder.Services.AddDbContext<MdmsDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<CurrentUserService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<MdmsDbContext>();

    DbSeeder.Seed(db);
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();
