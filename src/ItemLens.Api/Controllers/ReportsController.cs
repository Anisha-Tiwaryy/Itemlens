using ItemLens.Application.Contracts;
using ItemLens.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ItemLens.Api.Controllers;

[ApiController]
[Route("api/reports")]
public sealed class ReportsController(PilotReviewService pilot) : ControllerBase
{
    /// <summary>Pilot size, reliability and how each detector scored against the planted problems.</summary>
    [HttpGet("pilot")]
    public PilotOverviewDto Pilot() => pilot.GetOverview();

    [HttpGet("integrity")]
    public IntegritySummaryDto Integrity() => pilot.GetIntegritySummary();
}
