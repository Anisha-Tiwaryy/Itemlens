using ItemLens.Application.Abstractions;
using ItemLens.Domain;
using Microsoft.EntityFrameworkCore;

namespace ItemLens.Infrastructure.Persistence;

public sealed class EfAssessmentRepository(ItemLensDbContext db) : IAssessmentRepository
{
    public async Task<IReadOnlyList<Assessment>> ListAsync(CancellationToken ct = default) =>
        await db.Assessments.Include(a => a.Items).OrderBy(a => a.Code).ToListAsync(ct);

    public Task<Assessment?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.Assessments.Include(a => a.Items.OrderBy(i => i.Position)).FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<bool> AnyAsync(CancellationToken ct = default) => db.Assessments.AnyAsync(ct);

    public async Task AddAsync(Assessment assessment, CancellationToken ct = default)
    {
        db.Assessments.Add(assessment);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(Assessment assessment, CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

public sealed class EfAttemptRepository(ItemLensDbContext db) : IAttemptRepository
{
    public Task<Attempt?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.Attempts.Include(a => a.Responses).FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task AddAsync(Attempt attempt, CancellationToken ct = default)
    {
        db.Attempts.Add(attempt);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(Attempt attempt, CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
