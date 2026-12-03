using System.Text.Json.Serialization;
using ItemLens.Api.Middleware;
using ItemLens.Application.Common;
using ItemLens.Application.Services;
using ItemLens.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? new[] { "http://localhost:5173" })
    .AllowAnyHeader().AllowAnyMethod()));

// Layers: API -> Application services -> repositories (EF Core on SQL Server, or in memory).
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<PilotReviewService>(_ => new PilotReviewService());
builder.Services.AddSingleton<IPilotNorms>(sp => sp.GetRequiredService<PilotReviewService>());
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<IAssessmentService, AssessmentService>();
builder.Services.AddScoped<IAttemptService, AttemptService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await DependencyInjection.EnsureDatabaseAsync(scope.ServiceProvider);
    var pilot = scope.ServiceProvider.GetRequiredService<PilotReviewService>();
    await pilot.SeedAsync(scope.ServiceProvider.GetRequiredService<ItemLens.Application.Abstractions.IAssessmentRepository>());
}

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseCors();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.Run();

/// <summary>Exposed so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
