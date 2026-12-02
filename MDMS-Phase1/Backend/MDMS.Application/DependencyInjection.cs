using MDMS.Application.Zones;
using Microsoft.Extensions.DependencyInjection;

namespace MDMS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ZoneReadService>();
        return services;
    }
}
