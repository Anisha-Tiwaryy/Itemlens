using ItemLens.Application.Abstractions;
using ItemLens.Infrastructure.InMemory;
using ItemLens.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ItemLens.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the data access layer. "Database:Provider" selects SqlServer (default), Sqlite or InMemory;
    /// the connection string comes from ConnectionStrings:ItemLens.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        string provider = config["Database:Provider"] ?? "SqlServer";
        string? connection = config.GetConnectionString("ItemLens");

        switch (provider.ToLowerInvariant())
        {
            case "inmemory":
                services.AddSingleton<IAssessmentRepository, InMemoryAssessmentRepository>();
                services.AddSingleton<IAttemptRepository, InMemoryAttemptRepository>();
                break;
            case "sqlite":
                services.AddDbContext<ItemLensDbContext>(o => o.UseSqlite(connection ?? "Data Source=itemlens.db"));
                AddEfRepositories(services);
                break;
            case "sqlserver":
                services.AddDbContext<ItemLensDbContext>(o => o.UseSqlServer(
                    connection ?? throw new InvalidOperationException("ConnectionStrings:ItemLens is required for SQL Server."),
                    sql => sql.EnableRetryOnFailure(3)));
                AddEfRepositories(services);
                break;
            default:
                throw new InvalidOperationException($"Unknown Database:Provider '{provider}'. Use SqlServer, Sqlite or InMemory.");
        }
        return services;
    }

    private static void AddEfRepositories(IServiceCollection services)
    {
        services.AddScoped<IAssessmentRepository, EfAssessmentRepository>();
        services.AddScoped<IAttemptRepository, EfAttemptRepository>();
    }

    /// <summary>Creates the schema if needed (EF-backed providers only).</summary>
    public static async Task EnsureDatabaseAsync(IServiceProvider scoped, CancellationToken ct = default)
    {
        var db = scoped.GetService<ItemLensDbContext>();
        if (db is not null) await db.Database.EnsureCreatedAsync(ct);
    }
}
