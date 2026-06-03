using LexAgent.Api.Contracts;
using LexAgent.Api.Services;

using Microsoft.AspNetCore.Mvc;

namespace LexAgent.Api.Controllers;

[ApiController]
[Route("api/research")]
public class ResearchController : ControllerBase
{
    private readonly IResearchResponseBuilder _researchResponseBuilder;

    public ResearchController(IResearchResponseBuilder researchResponseBuilder)
    {
        _researchResponseBuilder = researchResponseBuilder;
    }

    [HttpPost("generatecontract")]
    [ProducesResponseType(typeof(ResearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<ResearchResponse> RunResearch([FromBody] ResearchRequest request)
    {
        if (request.RecencyWindowMonths <= 0)
        {
            return BadRequest("recency_window_months must be greater than 0.");
        }

        return Ok(_researchResponseBuilder.Build(request));
    }
}