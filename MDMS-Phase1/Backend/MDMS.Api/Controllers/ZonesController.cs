using MDMS.Application.ReadModels;
using MDMS.Application.Zones;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Api.Controllers;

[ApiController]
[Route("api/zones")]
public sealed class ZonesController(ZoneReadService service) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ZoneSummary>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ZoneSummary>>> Get(CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(cancellationToken));
}
