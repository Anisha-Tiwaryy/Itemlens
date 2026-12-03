using ItemLens.Domain;

namespace ItemLens.Application.Abstractions;

/// <summary>Data access for assessments and their items. Implemented with EF Core (SQL Server or SQLite) and in memory.</summary>
public interface IAssessmentRepository
{
    Task<IReadOnlyList<Assessment>> ListAsync(CancellationToken ct = default);

    /// <summary>Returns the assessment with its items, or null.</summary>
    Task<Assessment?> GetAsync(Guid id, CancellationToken ct = default);

    Task<bool> AnyAsync(CancellationToken ct = default);
    Task AddAsync(Assessment assessment, CancellationToken ct = default);

    /// <summary>Persists changes to an assessment loaded through this repository (for example item status changes).</summary>
    Task SaveAsync(Assessment assessment, CancellationToken ct = default);
}

public interface IAttemptRepository
{
    /// <summary>Returns the attempt with its responses, or null.</summary>
    Task<Attempt?> GetAsync(Guid id, CancellationToken ct = default);

    Task AddAsync(Attempt attempt, CancellationToken ct = default);

    /// <summary>Persists changes to an attempt loaded through this repository.</summary>
    Task SaveAsync(Attempt attempt, CancellationToken ct = default);
}
