using System.Net;
using System.Net.Http.Json;
using ItemLens.Application.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ItemLens.Tests.Integration;

/// <summary>Hosts the real API in memory (controllers, middleware, DI) with the in-memory repositories.</summary>
public sealed class ApiTests : IClassFixture<ApiTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        public Factory() => Environment.SetEnvironmentVariable("Database__Provider", "InMemory");
    }

    private readonly HttpClient _client;

    public ApiTests(Factory factory) => _client = factory.CreateClient();

    private async Task<Guid> AssessmentId() =>
        (await _client.GetFromJsonAsync<List<AssessmentSummaryDto>>("/api/assessments"))!.Single().Id;

    [Fact]
    public async Task Health_endpoint_is_up() =>
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health")).StatusCode);

    [Fact]
    public async Task Start_answer_and_submit_returns_a_score()
    {
        var id = await AssessmentId();
        var start = await _client.PostAsJsonAsync("/api/attempts", new StartAttemptRequest(id, "api-test"));
        Assert.Equal(HttpStatusCode.Created, start.StatusCode);
        var started = (await start.Content.ReadFromJsonAsync<AttemptStartedDto>())!;

        var answer = await _client.PutAsJsonAsync($"/api/attempts/{started.AttemptId}/responses/1", new RecordResponseRequest('A', 30_000));
        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);

        var submit = await _client.PostAsync($"/api/attempts/{started.AttemptId}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        var score = (await submit.Content.ReadFromJsonAsync<ScoreResultDto>())!;
        Assert.True(score.ScoredItems > 0);

        var again = await _client.PostAsync($"/api/attempts/{started.AttemptId}/submit", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Errors_come_back_as_problem_details()
    {
        var missing = await _client.PostAsync($"/api/attempts/{Guid.NewGuid()}/submit", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Item_health_lists_every_item_with_a_status()
    {
        var id = await AssessmentId();
        var items = await _client.GetFromJsonAsync<List<ItemHealthDto>>($"/api/assessments/{id}/item-health");
        Assert.Equal(40, items!.Count);
        Assert.Contains(items, i => i.Status == "UnderReview");
    }
}
