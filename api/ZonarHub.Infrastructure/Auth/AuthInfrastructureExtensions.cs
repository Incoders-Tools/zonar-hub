using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ZonarHub.Application.Abstractions;

namespace ZonarHub.Infrastructure.Auth;

internal static class AuthInfrastructureExtensions
{
    internal static IServiceCollection AddAuthInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Secret), $"{JwtOptions.SectionName}:Secret is required.")
            .ValidateOnStart();

        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IDevelopmentMasterCode>(sp =>
            new DevelopmentMasterCode(sp.GetRequiredService<IHostEnvironment>(), configuration));

        return services;
    }
}
