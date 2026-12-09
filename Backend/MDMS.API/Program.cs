using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using MDMS.Infrastructure.Repositories;
using MDMS.Application.Interfaces;
using MDMS.Application.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using MDMS.Infrastructure.Services;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using MDMS.Application.Options;
using MDMS.Infrastructure.Messaging;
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
builder.Services.AddIdentityCore<ApplicationUser>(
    options =>
    {
        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = true;

        options.Lockout.MaxFailedAccessAttempts = 5;

        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(15);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<MdmsDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.Configure<DataProtectionTokenProviderOptions>(
    options =>
    {
        options.TokenLifespan =
            TimeSpan.FromMinutes(30);
    });
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "JWT signing key is missing.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "JWT issuer is missing.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "JWT audience is missing.");

if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "JWT signing key must be at least 32 bytes.");
}

builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtIssuer,
                ValidAudience = jwtAudience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtKey)),

                ClockSkew = TimeSpan.Zero
            };
            options.MapInboundClaims = false;

options.TokenValidationParameters.RoleClaimType =
    ClaimTypes.Role;

options.TokenValidationParameters.NameClaimType =
    JwtRegisteredClaimNames.Sub;

options.Events = new JwtBearerEvents
{
    OnTokenValidated = async context =>
    {
        var principal = context.Principal;

        var identityId = principal?
            .FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        var profileClaim = principal?
            .FindFirst("profile_id")?.Value;

        var stamp = principal?
            .FindFirst("security_stamp")?.Value;

        var role = principal?
            .FindFirst(ClaimTypes.Role)?.Value;

        if (identityId == null ||
            !int.TryParse(profileClaim, out int profileId))
        {
            context.Fail("Invalid identity.");
            return;
        }

        var db = context.HttpContext.RequestServices
            .GetRequiredService<MdmsDbContext>();

        var manager = context.HttpContext.RequestServices
            .GetRequiredService<UserManager<ApplicationUser>>();

        var account = await manager.FindByIdAsync(identityId);

        if (account == null ||
            account.ProfileId != profileId ||
            account.SecurityStamp != stamp)
        {
            context.Fail("Account session is invalid.");
            return;
        }

        var profile = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == profileId);

        if (profile == null ||
            profile.Status != "Active" ||
            profile.Role != role)
        {
            context.Fail("Account is inactive or permissions changed.");
            return;
        }

        if (!await manager.IsInRoleAsync(account, role!))
        {
            context.Fail("Role is no longer valid.");
            return;
        }

        if (profile.ZoneId.HasValue)
        {
            var activeZone = await db.Zones.AnyAsync(
                z => z.Id == profile.ZoneId.Value &&
                     z.Status == "Active");

            if (!activeZone)
            {
                context.Fail("Assigned zone is inactive.");
                return;
            }
        }

        // Identity comes from the validated token + trusted DB record,
        // never from client-supplied IDs, headers or request bodies.
        var current = context.HttpContext.RequestServices
            .GetRequiredService<CurrentUserService>();

        current.IsAuthenticated = true;
        current.UserId = profile.Id;
        current.Role = profile.Role;
        current.ZoneId = profile.ZoneId;
        current.Name = profile.Name;
        current.Email = profile.Email;
    }
};

    }
    );

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("EnterpriseOnly",
        policy => policy.RequireRole("Enterprise"));

    options.AddPolicy("ZoneOnly",
        policy => policy.RequireRole("ZoneAdmin"));

    options.AddPolicy("ConsumerOnly",
        policy => policy.RequireRole("Consumer"));

    // Require authentication by default
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// Register the read service and its repository.
builder.Services.AddScoped<
    IReadRepository, ReadRepository>();

builder.Services.AddScoped<ReadService>();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});
builder.Services.AddScoped<CurrentUserService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<AccountSetupService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<
    ICurrentAccount,
    CurrentAccount>();
// ---- Phase 3: billing, payments, alerts and bulk meter commands ----
builder.Services.Configure<BillingOptions>(
    builder.Configuration.GetSection(BillingOptions.Section));
builder.Services.Configure<PaymentOptions>(
    builder.Configuration.GetSection(PaymentOptions.Section));
builder.Services.Configure<RabbitMqOptions>(
    builder.Configuration.GetSection(RabbitMqOptions.Section));

builder.Services.AddScoped<PeriodReadingReader>();
builder.Services.AddScoped<IAlertService, AlertService>();
builder.Services.AddScoped<IBillingService, BillingService>();
builder.Services.AddScoped<IPaymentGateway, MockPaymentGateway>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IBulkCommandService, BulkCommandService>();

// One long-lived RabbitMQ connection for publishing.
builder.Services.AddSingleton<
    IMeterCommandPublisher, RabbitMqMeterCommandPublisher>();

var app = builder.Build();

// Enable centralized exception handling and response compression.
app.UseExceptionHandler();
app.UseResponseCompression();

// Expose OpenAPI and prepare the database in development.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Development always migrates and seeds. In Docker (Production) set
// Database__AutoMigrate=true to do the same on startup.
if (app.Environment.IsDevelopment() ||
    app.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<MdmsDbContext>();

    await db.Database.MigrateAsync();

    await DbSeeder.SeedAsync(db);

    var userManager = scope.ServiceProvider
    .GetRequiredService<UserManager<ApplicationUser>>();

    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole>>();

    await IdentitySeeder.SeedAsync(
        db,
        userManager,
        roleManager,
        app.Configuration);

}

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

// Anonymous liveness probe (used by Docker and the smoke test).
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }))
    .AllowAnonymous();

app.Run();