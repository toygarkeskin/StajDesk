using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Messaging;
using StajDesk.Infrastructure.Security;
using StajDesk.Infrastructure.Seed;

namespace StajDesk.Infrastructure;

public static class DependencyInjection
{
    /// <summary>API ve Worker'ın ortak kullandığı veri ve mesajlaşma altyapısı.</summary>
    public static IServiceCollection AddStajDeskInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton(TimeProvider.System);
        // Alan şifreleme anahtarları: yoksa uygulama açılmaz (şifreli alan sessizce düz yazılmaz).
        SecretGuard.EnsureConfigured(config, "Encryption:Keys:1");
        var keys = config.GetSection("Encryption:Keys").GetChildren().ToDictionary(c => c.Key, c => c.Value);
        var current = config.GetValue<int?>("Encryption:CurrentVersion") ?? keys.Keys.Select(int.Parse).Max();
        var crypto = FieldCrypto.FromConfig(keys, current);
        FieldCryptoProvider.Configure(crypto);
        services.AddSingleton(crypto);
        services.AddScoped<AuditInterceptor>();
        services.AddScoped<ReadOnlyInterceptor>();
        services.AddDbContext<AppDbContext>((sp, o) => o
            .UseNpgsql(config.GetConnectionString("Postgres"), npg => npg.EnableRetryOnFailure(3))
            .AddInterceptors(sp.GetRequiredService<AuditInterceptor>(), sp.GetRequiredService<ReadOnlyInterceptor>()));

        services.Configure<RabbitMqOptions>(config.GetSection("RabbitMq"));
        services.AddSingleton<RabbitMqPublisher>();
        services.AddScoped<IEventBus, OutboxEventBus>();
        services.AddScoped<OutboxDispatcher>();
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.Configure<Email.SmtpOptions>(config.GetSection("Smtp"));
        services.AddSingleton<Email.IEmailSender, Email.SmtpEmailSender>();
        services.AddScoped<DbSeeder>();
        services.AddScoped<FieldEncryptionMigrator>();
        return services;
    }
}
