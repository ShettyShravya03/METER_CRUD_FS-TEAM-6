using Microsoft.AspNetCore.Authentication.Cookies;
using MDMS.Web.Services.ApiClient;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

builder.Services.AddHttpContextAccessor();

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);

    options.Cookie.Name = "MDMS.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;

    options.Cookie.SecurePolicy =
        CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddAuthentication(
    CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";

        options.AccessDeniedPath = "/access-denied";

        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);

        options.SlidingExpiration = false;

        options.Cookie.Name = "MDMS.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.Cookie.SecurePolicy =
            CookieSecurePolicy.SameAsRequest;
    });

builder.Services.AddAuthorization();

builder.Services.AddTransient<JwtHandler>();

builder.Services.AddHttpClient<MdmsClient>(client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["Backend:BaseUrl"]
        ?? throw new InvalidOperationException(
            "Backend URL is missing."));

    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddHttpMessageHandler<JwtHandler>();

builder.Services.AddHttpClient("IndiaPinCodes", client =>
{
    client.BaseAddress = new Uri(
        "https://livingatlas.esri.in/server1/rest/services/India/Pincode_Boundary_2025/MapServer/0/");
    client.Timeout = TimeSpan.FromSeconds(6);
});

var app = builder.Build();

app.UseExceptionHandler("/error/500");

app.UseStatusCodePagesWithReExecute("/error/{0}");

if (!app.Environment.IsDevelopment() &&
    app.Configuration.GetValue("Web:UseHttpsRedirection", true))
{
    // Docker Compose serves plain HTTP inside the container network and sets
    // Web__UseHttpsRedirection=false.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();