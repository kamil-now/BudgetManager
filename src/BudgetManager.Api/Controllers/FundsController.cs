using BudgetManager.Application.Commands;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class FundsController(IMediator mediator) : BaseController
{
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
}
