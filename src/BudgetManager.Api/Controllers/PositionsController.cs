using BudgetManager.Application.Commands;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class PositionsController(IMediator mediator) : BaseController
{
    [HttpPost]
    public async Task<ActionResult> CreatePosition([FromBody] CreatePositionCommand request)
    {
        var id = await mediator.Send(request);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpPut("{positionId}")]
    public async Task<ActionResult> UpdatePosition([FromRoute] Guid positionId, [FromBody] UpdatePositionCommand request)
    {
        if (positionId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{positionId}")]
    public async Task<ActionResult> DeletePosition([FromRoute] Guid positionId)
    {
        await mediator.Send(new DeletePositionCommand(positionId));
        return NoContent();
    }

    [HttpPost("{positionId}/close")]
    public async Task<ActionResult> ClosePosition([FromRoute] Guid positionId, [FromBody] ClosePositionCommand request)
    {
        if (positionId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpPost("{positionId}/reopen")]
    public async Task<ActionResult> ReopenPosition([FromRoute] Guid positionId)
    {
        await mediator.Send(new ReopenPositionCommand(positionId));
        return NoContent();
    }
}
