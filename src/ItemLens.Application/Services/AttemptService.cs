using ItemLens.Application.Abstractions;
using ItemLens.Application.Common;
using ItemLens.Application.Contracts;
using ItemLens.Domain;

namespace ItemLens.Application.Services;

public interface IAttemptService
{
    Task<AttemptStartedDto> StartAsync(StartAttemptRequest request, CancellationToken ct = default);
    Task RecordResponseAsync(Guid attemptId, int itemId, RecordResponseRequest request, CancellationToken ct = default);
    Task<ScoreResultDto> SubmitAsync(Guid attemptId, CancellationToken ct = default);
}

/// <summary>Business rules for a candidate's sitting: start, answer (and change answers) within the time limit, submit once.</summary>
public sealed class AttemptService(
    IAssessmentRepository assessments, IAttemptRepository attempts, IPilotNorms norms, IClock clock) : IAttemptService
{
    /// <summary>Upper bound on time recorded for a single answer, to reject corrupt client timings.</summary>
    public const int MaxElapsedMs = 60 * 60 * 1000;

    /// <summary>Small allowance for network latency on the last answer.</summary>
    public static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(5);

    public async Task<AttemptStartedDto> StartAsync(StartAttemptRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.CandidateRef))
            throw new ValidationException("CandidateRef is required.");
        if (request.CandidateRef.Length > 64)
            throw new ValidationException("CandidateRef must be 64 characters or fewer.");

        var assessment = await assessments.GetAsync(request.AssessmentId, ct)
            ?? throw new NotFoundException($"Assessment {request.AssessmentId} was not found.");

        var now = clock.UtcNow;
        var attempt = new Attempt
        {
            Id = Guid.NewGuid(),
            AssessmentId = assessment.Id,
            CandidateRef = request.CandidateRef.Trim(),
            StartedAt = now,
            Deadline = now.AddMinutes(assessment.TimeLimitMinutes),
        };
        await attempts.AddAsync(attempt, ct);
        return new AttemptStartedDto(attempt.Id, attempt.StartedAt, attempt.Deadline);
    }

    public async Task RecordResponseAsync(Guid attemptId, int itemId, RecordResponseRequest request, CancellationToken ct = default)
    {
        var attempt = await LoadOpenAttemptAsync(attemptId, ct);
        char option = char.ToUpperInvariant(request.Option);
        if (!Item.IsValidOption(option))
            throw new ValidationException("Option must be A, B, C or D.");
        if (request.ElapsedMs is < 0 or > MaxElapsedMs)
            throw new ValidationException($"ElapsedMs must be between 0 and {MaxElapsedMs}.");

        var assessment = await assessments.GetAsync(attempt.AssessmentId, ct)
            ?? throw new NotFoundException($"Assessment {attempt.AssessmentId} was not found.");
        if (assessment.Items.All(i => i.Id != itemId))
            throw new ValidationException($"Item {itemId} is not part of this assessment.");

        var now = clock.UtcNow;
        var existing = attempt.Responses.FirstOrDefault(r => r.ItemId == itemId);
        if (existing is null)
        {
            attempt.Responses.Add(new AttemptResponse { AttemptId = attempt.Id, ItemId = itemId, SelectedOption = option, ElapsedMs = request.ElapsedMs, AnsweredAt = now });
        }
        else
        {
            // Changing an answer: keep the latest choice and add the extra time spent on the item.
            existing.SelectedOption = option;
            existing.ElapsedMs = (int)Math.Min(MaxElapsedMs, (long)existing.ElapsedMs + request.ElapsedMs);
            existing.AnsweredAt = now;
        }
        await attempts.SaveAsync(attempt, ct);
    }

    public async Task<ScoreResultDto> SubmitAsync(Guid attemptId, CancellationToken ct = default)
    {
        var attempt = await attempts.GetAsync(attemptId, ct)
            ?? throw new NotFoundException($"Attempt {attemptId} was not found.");
        if (attempt.IsSubmitted)
            throw new ConflictException("This attempt has already been submitted.");

        var assessment = await assessments.GetAsync(attempt.AssessmentId, ct)
            ?? throw new NotFoundException($"Assessment {attempt.AssessmentId} was not found.");

        // Submitting after the deadline is allowed (the timer may have auto-submitted); late answers were already rejected.
        var result = LiveScoring.Score(assessment, attempt, norms);
        attempt.SubmittedAt = clock.UtcNow;
        attempt.RawScore = result.RawScore;
        attempt.ScoredItemCount = result.ScoredItems;
        attempt.Percentile = result.Percentile;
        attempt.ResponseTimeEffort = result.ResponseTimeEffort;
        attempt.IntegrityFlags = result.IntegrityFlags.Count == 0 ? null : string.Join(" | ", result.IntegrityFlags);
        await attempts.SaveAsync(attempt, ct);
        return result;
    }

    private async Task<Attempt> LoadOpenAttemptAsync(Guid attemptId, CancellationToken ct)
    {
        var attempt = await attempts.GetAsync(attemptId, ct)
            ?? throw new NotFoundException($"Attempt {attemptId} was not found.");
        if (attempt.IsSubmitted)
            throw new ConflictException("This attempt has already been submitted.");
        if (clock.UtcNow > attempt.Deadline + GracePeriod)
            throw new ConflictException("The time limit for this attempt has passed.");
        return attempt;
    }
}
