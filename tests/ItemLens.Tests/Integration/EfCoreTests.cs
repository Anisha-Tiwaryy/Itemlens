using ItemLens.Application.Contracts;
using ItemLens.Application.Services;
using ItemLens.Domain;
using ItemLens.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ItemLens.Tests.Integration;

/// <summary>
/// Runs the real EF Core model and repositories against a real database.
/// Default: in-memory SQLite. If ITEMLENS_TEST_SQLSERVER holds a SQL Server connection string
/// (as in the CI sqlserver job), each test gets its own throwaway SQL Server database instead.
/// </summary>
public sealed class EfCoreTests : IDisposable
{
    private static readonly string? SqlServer = Environment.GetEnvironmentVariable("ITEMLENS_TEST_SQLSERVER");
    private readonly SqliteConnection? _sqlite;
    private readonly string? _sqlServerConnection;

    public EfCoreTests()
    {
        if (string.IsNullOrWhiteSpace(SqlServer))
        {
            _sqlite = new SqliteConnection("Data Source=:memory:");
            _sqlite.Open();
        }
        else
        {
            _sqlServerConnection = new SqlConnectionStringBuilder(SqlServer) { InitialCatalog = $"ItemLensTest_{Guid.NewGuid():N}" }.ConnectionString;
        }
    }

    public void Dispose()
    {
        if (_sqlServerConnection is not null)
        {
            using var db = new ItemLensDbContext(Options());
            db.Database.EnsureDeleted();
        }
        _sqlite?.Dispose();
    }

    private DbContextOptions<ItemLensDbContext> Options() => _sqlite is not null
        ? new DbContextOptionsBuilder<ItemLensDbContext>().UseSqlite(_sqlite).Options
        : new DbContextOptionsBuilder<ItemLensDbContext>().UseSqlServer(_sqlServerConnection!).Options;

    private ItemLensDbContext NewContext()
    {
        var db = new ItemLensDbContext(Options());
        db.Database.EnsureCreated();
        return db;
    }

    [Fact]
    public async Task Seeding_persists_the_assessment_with_review_holds()
    {
        var pilot = new PilotReviewService();
        await using (var db = NewContext())
            await pilot.SeedAsync(new EfAssessmentRepository(db));

        await using var read = NewContext();
        var stored = await new EfAssessmentRepository(read).GetAsync(pilot.AssessmentId);

        Assert.NotNull(stored);
        Assert.Equal(40, stored!.Items.Count);
        Assert.Equal(Enumerable.Range(1, 40), stored.Items.Select(i => i.Position));
        Assert.Equal(pilot.Result.Items.Count(i => i.Priority == ItemLens.Application.Analysis.ReviewPriority.P1),
            stored.Items.Count(i => i.Status == ItemStatus.UnderReview));
    }

    [Fact]
    public async Task Seeding_twice_does_not_duplicate()
    {
        var pilot = new PilotReviewService();
        await using var db = NewContext();
        var repo = new EfAssessmentRepository(db);
        await pilot.SeedAsync(repo);
        await pilot.SeedAsync(repo);
        Assert.Equal(1, await db.Assessments.CountAsync());
    }

    [Fact]
    public async Task A_full_attempt_round_trips_through_the_database()
    {
        var pilot = new PilotReviewService();
        Guid attemptId;
        await using (var db = NewContext())
        {
            var assessments = new EfAssessmentRepository(db);
            await pilot.SeedAsync(assessments);
            var service = new AttemptService(assessments, new EfAttemptRepository(db), pilot, new ItemLens.Application.Common.SystemClock());
            var started = await service.StartAsync(new StartAttemptRequest(pilot.AssessmentId, "cand-db"));
            attemptId = started.AttemptId;
            await service.RecordResponseAsync(attemptId, 1, new RecordResponseRequest('A', 30_000));
            await service.RecordResponseAsync(attemptId, 1, new RecordResponseRequest('B', 5_000));
            await service.RecordResponseAsync(attemptId, 2, new RecordResponseRequest('C', 25_000));
            await service.SubmitAsync(attemptId);
        }

        await using var read = NewContext();
        var attempt = await new EfAttemptRepository(read).GetAsync(attemptId);
        Assert.NotNull(attempt);
        Assert.True(attempt!.IsSubmitted);
        Assert.Equal(2, attempt.Responses.Count);
        var first = attempt.Responses.Single(r => r.ItemId == 1);
        Assert.Equal('B', first.SelectedOption);
        Assert.Equal(35_000, first.ElapsedMs);
        Assert.NotNull(attempt.RawScore);
    }

    [Fact]
    public async Task The_database_rejects_two_rows_for_the_same_item_in_one_attempt()
    {
        var pilot = new PilotReviewService();
        await using var db = NewContext();
        await pilot.SeedAsync(new EfAssessmentRepository(db));
        var attempt = new Attempt { Id = Guid.NewGuid(), AssessmentId = pilot.AssessmentId, CandidateRef = "dup", StartedAt = DateTimeOffset.UtcNow, Deadline = DateTimeOffset.UtcNow.AddMinutes(30) };
        attempt.Responses.Add(new AttemptResponse { AttemptId = attempt.Id, ItemId = 1, SelectedOption = 'A', ElapsedMs = 1, AnsweredAt = DateTimeOffset.UtcNow });
        attempt.Responses.Add(new AttemptResponse { AttemptId = attempt.Id, ItemId = 1, SelectedOption = 'B', ElapsedMs = 1, AnsweredAt = DateTimeOffset.UtcNow });
        db.Attempts.Add(attempt);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
