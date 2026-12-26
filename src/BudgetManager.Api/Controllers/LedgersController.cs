using BudgetManager.Application.Commands;
using BudgetManager.Application.Models;
using BudgetManager.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class LedgersController(IMediator mediator) : BaseController
{
    [HttpPost]
    public async Task<ActionResult> CreateLedger([FromBody] CreateLedgerCommand request)
    {
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetLedger), new { id }, id);
    }

    [HttpGet]
    public async Task<ActionResult> GetLedgers()
    {
        var ledgers = await mediator.Send(new GetLedgersQuery());
        return Ok(ledgers);
    }

    [HttpGet("defaults")]
    public async Task<ActionResult> GetLedgerDefaults()
    {
        var defaults = await mediator.Send(new GetLedgerDefaultsQuery());
        return Ok(defaults);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult> GetLedger([FromRoute] Guid id)
    {
        var ledger = await mediator.Send(new GetLedgerQuery(id));
        return Ok(ledger);
    }

    [HttpGet("{id}/feed")]
    public async Task<ActionResult> GetLedgerFeed([FromRoute] Guid id, [FromQuery] LedgerFeedFiltersDTO filters)
    {
        var feed = await mediator.Send(new GetLedgerFeedQuery(id, filters));
        return Ok(feed);
    }

    [HttpPost("{id}/allocations")]
    public async Task<ActionResult> CreateAllocation([FromRoute] Guid id, [FromBody] CreateAllocationCommand request)
    {
        if (id != request.LedgerId)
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
        if (id != request.LedgerId)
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
    public async Task<ActionResult> GetLedgerStatistics([FromRoute] Guid id, [FromQuery] LedgerStatisticsFiltersDTO filters)
    {
        var statistics = await mediator.Send(new GetLedgerStatisticsQuery(id, filters));
        return Ok(statistics);
    }
}
