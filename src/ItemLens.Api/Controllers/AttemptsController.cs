using ItemLens.Application.Contracts;
using ItemLens.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ItemLens.Api.Controllers;

[ApiController]
[Route("api/attempts")]
public sealed class AttemptsController(IAttemptService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AttemptStartedDto>> Start(StartAttemptRequest request, CancellationToken ct)
    {
        var started = await service.StartAsync(request, ct);
        return Created($"/api/attempts/{started.AttemptId}", started);
    }

    /// <summary>Records or changes the answer to one item. Idempotent per item: the latest choice wins.</summary>
    [HttpPut("{id:guid}/responses/{itemId:int}")]
    public async Task<IActionResult> Answer(Guid id, int itemId, RecordResponseRequest request, CancellationToken ct)
    {
        await service.RecordResponseAsync(id, itemId, request, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/submit")]
    public Task<ScoreResultDto> Submit(Guid id, CancellationToken ct) => service.SubmitAsync(id, ct);
}
