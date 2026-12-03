using System.Collections.Concurrent;
using ItemLens.Application.Abstractions;
using ItemLens.Domain;

namespace ItemLens.Infrastructure.InMemory;

/// <summary>Thread-safe in-memory store for demos and unit tests. Objects are shared by reference, so Save is a no-op.</summary>
public sealed class InMemoryAssessmentRepository : IAssessmentRepository
{
    private readonly ConcurrentDictionary<Guid, Assessment> _store = new();

    public Task<IReadOnlyList<Assessment>> ListAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Assessment>>(_store.Values.OrderBy(a => a.Code).ToList());

    public Task<Assessment?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_store.TryGetValue(id, out var a) ? a : null);

    public Task<bool> AnyAsync(CancellationToken ct = default) => Task.FromResult(!_store.IsEmpty);

    public Task AddAsync(Assessment assessment, CancellationToken ct = default)
    {
        if (!_store.TryAdd(assessment.Id, assessment))
            throw new InvalidOperationException($"Assessment {assessment.Id} already exists.");
        return Task.CompletedTask;
    }

    public Task SaveAsync(Assessment assessment, CancellationToken ct = default) => Task.CompletedTask;
}

public sealed class InMemoryAttemptRepository : IAttemptRepository
{
    private readonly ConcurrentDictionary<Guid, Attempt> _store = new();
    private int _nextResponseId;

    public Task<Attempt?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_store.TryGetValue(id, out var a) ? a : null);

    public Task AddAsync(Attempt attempt, CancellationToken ct = default)
    {
        if (!_store.TryAdd(attempt.Id, attempt))
            throw new InvalidOperationException($"Attempt {attempt.Id} already exists.");
        return Task.CompletedTask;
    }

    public Task SaveAsync(Attempt attempt, CancellationToken ct = default)
    {
        foreach (var r in attempt.Responses.Where(r => r.Id == 0))
            r.Id = Interlocked.Increment(ref _nextResponseId);
        return Task.CompletedTask;
    }
}
