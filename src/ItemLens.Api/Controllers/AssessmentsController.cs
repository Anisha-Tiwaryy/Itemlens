using ItemLens.Application.Contracts;
using ItemLens.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ItemLens.Api.Controllers;

[ApiController]
[Route("api/assessments")]
public sealed class AssessmentsController(IAssessmentService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AssessmentSummaryDto>> List(CancellationToken ct) => service.ListAsync(ct);

    /// <summary>The candidate view of a test: stems and options, no keys.</summary>
    [HttpGet("{id:guid}")]
    public Task<CandidateAssessmentDto> Get(Guid id, CancellationToken ct) => service.GetForCandidateAsync(id, ct);

    /// <summary>Reviewer view: item statistics, DIF, miskey and leak flags with review priority.</summary>
    [HttpGet("{id:guid}/item-health")]
    public Task<IReadOnlyList<ItemHealthDto>> ItemHealth(Guid id, CancellationToken ct) => service.GetItemHealthAsync(id, ct);

    public sealed record ReinstateRequest(char Key);

    [HttpPost("{id:guid}/items/{position:int}/reinstate")]
    public async Task<IActionResult> Reinstate(Guid id, int position, ReinstateRequest request, CancellationToken ct)
    {
        await service.ReinstateItemAsync(id, position, request.Key, ct);
        return NoContent();
    }
}
