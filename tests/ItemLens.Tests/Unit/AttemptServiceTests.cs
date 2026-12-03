using ItemLens.Application.Common;
using ItemLens.Application.Contracts;
using ItemLens.Application.Services;
using ItemLens.Domain;
using ItemLens.Infrastructure.InMemory;

namespace ItemLens.Tests.Unit;

public class AttemptServiceTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    }

    // Built once: the pilot simulation is the slow part.
    private static readonly PilotReviewService Pilot = new();
    private static readonly Assessment Template = PilotSimulatorAssessment();

    private readonly FakeClock _clock = new();
    private readonly InMemoryAssessmentRepository _assessments = new();
    private readonly InMemoryAttemptRepository _attempts = new();
    private readonly AttemptService _service;
    private readonly Assessment _assessment;

    public AttemptServiceTests()
    {
        _assessment = Clone(Template);
        _assessments.AddAsync(_assessment).GetAwaiter().GetResult();
        _service = new AttemptService(_assessments, _attempts, Pilot, _clock);
    }

    /// <summary>A fresh copy of the piloted assessment with the same review decisions, so tests do not share state.</summary>
    private static Assessment PilotSimulatorAssessment()
    {
        var repo = new InMemoryAssessmentRepository();
        var fresh = new PilotReviewService();
        fresh.SeedAsync(repo).GetAwaiter().GetResult();
        return repo.GetAsync(fresh.AssessmentId).GetAwaiter().GetResult()!;
    }

    private static Assessment Clone(Assessment a) => new()
    {
        Id = a.Id, Code = a.Code, Title = a.Title, TimeLimitMinutes = a.TimeLimitMinutes,
        Items = a.Items.Select(i => new Item
        {
            Id = i.Id, AssessmentId = i.AssessmentId, Position = i.Position, Stem = i.Stem,
            OptionA = i.OptionA, OptionB = i.OptionB, OptionC = i.OptionC, OptionD = i.OptionD,
            Key = i.Key, Status = i.Status, ReviewNote = i.ReviewNote,
        }).ToList(),
    };

    private Task<AttemptStartedDto> Start(string candidate = "cand-001") =>
        _service.StartAsync(new StartAttemptRequest(_assessment.Id, candidate));

    [Fact]
    public async Task Start_sets_the_deadline_from_the_time_limit()
    {
        var started = await Start();
        Assert.Equal(_clock.UtcNow.AddMinutes(30), started.Deadline);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Start_requires_a_candidate_reference(string candidate) =>
        await Assert.ThrowsAsync<ValidationException>(() => Start(candidate));

    [Fact]
    public async Task Start_rejects_an_unknown_assessment() =>
        await Assert.ThrowsAsync<NotFoundException>(() => _service.StartAsync(new StartAttemptRequest(Guid.NewGuid(), "x")));

    [Fact]
    public async Task Answers_after_the_deadline_are_rejected()
    {
        var started = await Start();
        _clock.UtcNow = started.Deadline + AttemptService.GracePeriod + TimeSpan.FromSeconds(1);
        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.RecordResponseAsync(started.AttemptId, 1, new RecordResponseRequest('A', 1000)));
    }

    [Fact]
    public async Task Answers_inside_the_grace_period_are_accepted()
    {
        var started = await Start();
        _clock.UtcNow = started.Deadline + TimeSpan.FromSeconds(2);
        await _service.RecordResponseAsync(started.AttemptId, 1, new RecordResponseRequest('A', 1000));
        var attempt = await _attempts.GetAsync(started.AttemptId);
        Assert.Single(attempt!.Responses);
    }

    [Theory]
    [InlineData('E', 1000)]
    [InlineData('A', -1)]
    [InlineData('A', AttemptService.MaxElapsedMs + 1)]
    public async Task Invalid_answers_are_rejected(char option, int elapsedMs)
    {
        var started = await Start();
        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.RecordResponseAsync(started.AttemptId, 1, new RecordResponseRequest(option, elapsedMs)));
    }

    [Fact]
    public async Task An_item_from_another_assessment_is_rejected()
    {
        var started = await Start();
        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.RecordResponseAsync(started.AttemptId, 999, new RecordResponseRequest('A', 1000)));
    }

    [Fact]
    public async Task Changing_an_answer_keeps_the_latest_choice_and_adds_the_time()
    {
        var started = await Start();
        await _service.RecordResponseAsync(started.AttemptId, 1, new RecordResponseRequest('a', 20_000));
        await _service.RecordResponseAsync(started.AttemptId, 1, new RecordResponseRequest('C', 5_000));
        var response = (await _attempts.GetAsync(started.AttemptId))!.Responses.Single();
        Assert.Equal('C', response.SelectedOption);
        Assert.Equal(25_000, response.ElapsedMs);
    }

    [Fact]
    public async Task Submit_scores_only_active_items_and_can_happen_once()
    {
        var started = await Start();
        foreach (var item in _assessment.Items)
            await _service.RecordResponseAsync(started.AttemptId, item.Id, new RecordResponseRequest(item.Key, 30_000));

        var result = await _service.SubmitAsync(started.AttemptId);

        int active = _assessment.Items.Count(i => i.Status == ItemStatus.Active);
        Assert.Equal(active, result.ScoredItems);
        Assert.Equal(active, result.RawScore);
        Assert.Equal(100.0, result.PercentCorrect);
        Assert.Empty(result.IntegrityFlags);
        await Assert.ThrowsAsync<ConflictException>(() => _service.SubmitAsync(started.AttemptId));
        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.RecordResponseAsync(started.AttemptId, 1, new RecordResponseRequest('A', 1000)));
    }

    [Fact]
    public async Task Rapid_guessing_is_flagged_on_submit()
    {
        var started = await Start("cand-rapid");
        foreach (var item in _assessment.Items)
            await _service.RecordResponseAsync(started.AttemptId, item.Id, new RecordResponseRequest('A', 800));

        var result = await _service.SubmitAsync(started.AttemptId);

        Assert.True(result.ResponseTimeEffort < 0.9);
        Assert.Contains(result.IntegrityFlags, f => f.StartsWith("Low effort"));
    }

    [Fact]
    public async Task Unanswered_items_are_reported()
    {
        var started = await Start();
        await _service.RecordResponseAsync(started.AttemptId, 1, new RecordResponseRequest('A', 30_000));
        var result = await _service.SubmitAsync(started.AttemptId);
        Assert.Contains(result.IntegrityFlags, f => f.StartsWith("Incomplete: 39"));
    }

    [Fact]
    public void Percentile_counts_half_of_tied_scores()
    {
        var norms = new double[] { 10, 20, 20, 30 };
        Assert.Equal(50.0, LiveScoring.Percentile(norms, 20), 9);   // 1 below + half of 2 tied
        Assert.Equal(0.0, LiveScoring.Percentile(norms, 5), 9);
        Assert.Equal(100.0, LiveScoring.Percentile(norms, 35), 9);
    }

    [Fact]
    public async Task Reinstating_a_held_item_returns_it_to_scoring_with_the_fixed_key()
    {
        var service = new AssessmentService(_assessments, Pilot);
        var held = _assessment.Items.First(i => i.Status == ItemStatus.UnderReview);
        int before = _assessment.Items.Count(i => i.Status == ItemStatus.Active);

        await service.ReinstateItemAsync(_assessment.Id, held.Position, 'b');

        Assert.Equal(ItemStatus.Active, held.Status);
        Assert.Equal('B', held.Key);
        Assert.Equal(before + 1, _assessment.Items.Count(i => i.Status == ItemStatus.Active));
        await Assert.ThrowsAsync<ConflictException>(() => service.ReinstateItemAsync(_assessment.Id, held.Position, 'B'));
    }

    [Fact]
    public async Task Candidates_never_receive_answer_keys()
    {
        var service = new AssessmentService(_assessments, Pilot);
        var view = await service.GetForCandidateAsync(_assessment.Id);
        Assert.Equal(40, view.Items.Count);
        Assert.DoesNotContain(typeof(CandidateItemDto).GetProperties(), p => p.Name.Contains("Key"));
    }
}
