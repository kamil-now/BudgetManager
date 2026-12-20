using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class BudgetsController(IMediator mediator) : BaseController
{
    [HttpGet("{budgetId}")]
    public async Task<ActionResult> GetBudget([FromRoute] Guid budgetId)
    {
        var budget = await mediator.Send(new GetBudgetQuery(budgetId));
        return Ok(budget);
    }

    [HttpPost]
    public async Task<ActionResult> CreateBudget([FromBody] CreateBudgetCommand request)
    {
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetBudget), new { budgetId = id }, id);
    }

    [HttpPut("{budgetId}")]
    public async Task<ActionResult> UpdateBudget([FromRoute] Guid budgetId, [FromBody] UpdateBudgetCommand request)
    {
        if (budgetId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{budgetId}")]
    public async Task<ActionResult> DeleteBudget([FromRoute] Guid budgetId)
    {
        await mediator.Send(new DeleteBudgetCommand(budgetId));
        return NoContent();
    }

    [HttpPut("{budgetId}/move")]
    public async Task<ActionResult> MoveBudget([FromRoute] Guid budgetId, [FromBody] MoveBudgetCommand request)
    {
        if (budgetId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }
}
