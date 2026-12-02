using MDMS.Application.Abstractions;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MDMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection using user-secrets or an environment variable.");

        services.AddDbContext<MdmsDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IMdmsReadRepository, MdmsReadRepository>();
        return services;
    }
}
