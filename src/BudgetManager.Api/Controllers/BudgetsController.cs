using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class BudgetsController(IMediator mediator) : BaseController
{
    [HttpPost]
    public async Task<ActionResult> CreateBudget([FromBody] CreateBudgetCommand request)
    {
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetBudget), new { id }, id);
    }

    [HttpPost("{id}/close")]
    public async Task<ActionResult> CloseBudget([FromRoute] Guid id, [FromBody] CloseBudgetCommand request)
    {
        if (id != request.BudgetId)
        {
            return BadRequest();
        }
        var successorId = await mediator.Send(request);
        return CreatedAtAction(nameof(GetBudget), new { id = successorId }, successorId);
    }

    [HttpGet]
    public async Task<ActionResult> GetBudgets()
    {
        var budgets = await mediator.Send(new GetBudgetsQuery());
        return Ok(budgets);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult> UpdateBudget([FromRoute] Guid id, [FromBody] UpdateBudgetCommand request)
    {
        if (id != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteBudget([FromRoute] Guid id)
    {
        await mediator.Send(new DeleteBudgetCommand(id));
        return NoContent();
    }

    [HttpGet("defaults")]
    public async Task<ActionResult> GetBudgetDefaults()
    {
        var defaults = await mediator.Send(new GetBudgetDefaultsQuery());
        return Ok(defaults);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult> GetBudget([FromRoute] Guid id)
    {
        var budget = await mediator.Send(new GetBudgetQuery(id));
        return Ok(budget);
    }

    [HttpGet("{id}/feed")]
    public async Task<ActionResult> GetBudgetFeed([FromRoute] Guid id, [FromQuery] BudgetFeedFiltersDTO filters)
    {
        var feed = await mediator.Send(new GetBudgetFeedQuery(id, filters));
        return Ok(feed);
    }

    [HttpPost("{id}/allocations")]
    public async Task<ActionResult> CreateAllocation([FromRoute] Guid id, [FromBody] CreateAllocationCommand request)
    {
        if (id != request.BudgetId)
        {
            return BadRequest();
        }
        var allocationId = await mediator.Send(request);
        return CreatedAtAction(nameof(GetAllocation), new { id, allocationId }, allocationId);
    }

    [HttpGet("{id}/allocations/{allocationId}")]
    public async Task<ActionResult> GetAllocation([FromRoute] Guid id, [FromRoute] Guid allocationId)
    {
        var allocation = await mediator.Send(new GetAllocationQuery(id, allocationId));
        return Ok(allocation);
    }

    [HttpPut("{id}/allocations/{allocationId}")]
    public async Task<ActionResult> UpdateAllocation([FromRoute] Guid allocationId, [FromBody] UpdateAllocationCommand request)
    {
        if (allocationId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{id}/allocations/{allocationId}")]
    public async Task<ActionResult> DeleteAllocation([FromRoute] Guid id, [FromRoute] Guid allocationId)
    {
        await mediator.Send(new DeleteAllocationCommand(id, allocationId));
        return NoContent();
    }

    [HttpGet("{id}/allocationTemplates")]
    public async Task<ActionResult> GetAllocationTemplates([FromRoute] Guid id)
    {
        var templates = await mediator.Send(new GetAllocationTemplatesQuery(id));
        return Ok(templates);
    }

    [HttpPost("{id}/allocationTemplates")]
    public async Task<ActionResult> CreateAllocationTemplate([FromRoute] Guid id, [FromBody] CreateAllocationTemplateCommand request)
    {
        if (id != request.BudgetId)
        {
            return BadRequest();
        }
        var templateId = await mediator.Send(request);
        return StatusCode(StatusCodes.Status201Created, templateId);
    }

    [HttpPut("{id}/allocationTemplates/{templateId}")]
    public async Task<ActionResult> UpdateAllocationTemplate([FromRoute] Guid templateId, [FromBody] UpdateAllocationTemplateCommand request)
    {
        if (templateId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{id}/allocationTemplates/{templateId}")]
    public async Task<ActionResult> DeleteAllocationTemplate([FromRoute] Guid id, [FromRoute] Guid templateId)
    {
        await mediator.Send(new DeleteAllocationTemplateCommand(id, templateId));
        return NoContent();
    }

    [HttpGet("{id}/statistics")]
    public async Task<ActionResult> GetBudgetStatistics([FromRoute] Guid id, [FromQuery] BudgetStatisticsFiltersDTO filters)
    {
        var statistics = await mediator.Send(new GetBudgetStatisticsQuery(id, filters));
        return Ok(statistics);
    }
}
