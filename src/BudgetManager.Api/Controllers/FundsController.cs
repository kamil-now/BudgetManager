using BudgetManager.Application.Commands;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class FundsController(IMediator mediator) : BaseController
{
    [HttpPost]
    public async Task<ActionResult> CreateFund([FromBody] CreateFundCommand request)
    {
        var id = await mediator.Send(request);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpPut("{fundId}")]
    public async Task<ActionResult> UpdateFund([FromRoute] Guid fundId, [FromBody] UpdateFundCommand request)
    {
        if (fundId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpPut("{fundId}/move")]
    public async Task<ActionResult> MoveFund([FromRoute] Guid fundId, [FromBody] MoveFundCommand request)
    {
        if (fundId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{fundId}")]
    public async Task<ActionResult> DeleteFund([FromRoute] Guid fundId)
    {
        await mediator.Send(new DeleteFundCommand(fundId));
        return NoContent();
    }
}
