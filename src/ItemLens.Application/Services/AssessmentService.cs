using ItemLens.Application.Abstractions;
using ItemLens.Application.Common;
using ItemLens.Application.Contracts;
using ItemLens.Domain;

namespace ItemLens.Application.Services;

public interface IAssessmentService
{
    Task<IReadOnlyList<AssessmentSummaryDto>> ListAsync(CancellationToken ct = default);
    Task<CandidateAssessmentDto> GetForCandidateAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ItemHealthDto>> GetItemHealthAsync(Guid id, CancellationToken ct = default);
    Task ReinstateItemAsync(Guid id, int position, char correctKey, CancellationToken ct = default);
}

public sealed class AssessmentService(IAssessmentRepository assessments, PilotReviewService pilot) : IAssessmentService
{
    public async Task<IReadOnlyList<AssessmentSummaryDto>> ListAsync(CancellationToken ct = default) =>
        (await assessments.ListAsync(ct))
            .Select(a => new AssessmentSummaryDto(a.Id, a.Code, a.Title, a.TimeLimitMinutes, a.Items.Count(i => i.Status == ItemStatus.Active)))
            .ToList();

    /// <summary>Items shown to a candidate: all items in order, never the key. Held items are still shown so pretest data keeps flowing.</summary>
    public async Task<CandidateAssessmentDto> GetForCandidateAsync(Guid id, CancellationToken ct = default)
    {
        var a = await LoadAsync(id, ct);
        var items = a.Items.Where(i => i.Status != ItemStatus.Retired).OrderBy(i => i.Position)
            .Select(i => new CandidateItemDto(i.Id, i.Position, i.Stem,
                Item.OptionLabels.ToDictionary(l => l, l => i.OptionText(l))))
            .ToList();
        return new CandidateAssessmentDto(a.Id, a.Title, a.TimeLimitMinutes, items);
    }

    public async Task<IReadOnlyList<ItemHealthDto>> GetItemHealthAsync(Guid id, CancellationToken ct = default) =>
        pilot.GetItemHealth(await LoadAsync(id, ct));

    /// <summary>A reviewer clears a held item, optionally fixing its key, and it returns to scoring.</summary>
    public async Task ReinstateItemAsync(Guid id, int position, char correctKey, CancellationToken ct = default)
    {
        char key = char.ToUpperInvariant(correctKey);
        if (!Item.IsValidOption(key)) throw new ValidationException("Key must be A, B, C or D.");
        var a = await LoadAsync(id, ct);
        var item = a.Items.FirstOrDefault(i => i.Position == position)
            ?? throw new NotFoundException($"Item {position} was not found.");
        if (item.Status != ItemStatus.UnderReview)
            throw new ConflictException($"Item {position} is not under review.");
        item.Key = key;
        item.Status = ItemStatus.Active;
        item.ReviewNote = $"Reinstated by reviewer with key {key}.";
        await assessments.SaveAsync(a, ct);
    }

    private async Task<Assessment> LoadAsync(Guid id, CancellationToken ct) =>
        await assessments.GetAsync(id, ct) ?? throw new NotFoundException($"Assessment {id} was not found.");
}
