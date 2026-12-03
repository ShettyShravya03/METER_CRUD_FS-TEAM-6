using MDMS.Web.Services.ApiClient;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Configure the backend client used by the MVC preview pages.
builder.Services.AddHttpClient<MdmsClient>(
    client =>
    {
        client.BaseAddress = new Uri(
            builder.Configuration[
                "Backend:BaseUrl"]
            ?? throw new InvalidOperationException(
                "Backend URL is missing."));

        client.Timeout = TimeSpan.FromSeconds(20);
    });

var app = builder.Build();

// Render utility views for unhandled exceptions and HTTP errors.
app.UseExceptionHandler("/error/500");

app.UseStatusCodePagesWithReExecute(
    "/error/{0}");

app.UseStaticFiles();

app.UseRouting();

app.MapControllers();

app.Run();