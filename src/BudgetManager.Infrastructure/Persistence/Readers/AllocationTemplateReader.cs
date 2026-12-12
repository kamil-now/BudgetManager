using BudgetManager.Application.Interfaces;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BudgetManager.Infrastructure.Persistence.Readers;

public sealed class AllocationTemplateReader(ApplicationDbContext dbContext) : IAllocationTemplateReader
{
    public async Task<IEnumerable<AllocationTemplateDetails>> ReadAsync(Guid budgetId, CancellationToken cancellationToken = default)
    {
        var templates = await dbContext.AllocationTemplates
            .AsNoTracking()
            .Where(x => x.BudgetId == budgetId)
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Lines = x.Lines.Select(line => new
                {
                    line.FundId,
                    FundName = line.Fund.Name,
                    line.Sequence,
                    Type = EF.Property<AllocationType>(line, "Type"),
                    Amount = line is FixedAllocationTemplateLine ? (decimal?)((FixedAllocationTemplateLine)line).Amount : null,
                    Percent = line is PercentAllocationTemplateLine ? (decimal?)((PercentAllocationTemplateLine)line).Percent : null
                }).ToList()
            })
            .ToArrayAsync(cancellationToken);

        return [.. templates.Select(template => new AllocationTemplateDetails(
            template.Id,
            template.Name,
            [.. template.Lines
                .OrderBy(x => x.Sequence)
                .Select(x => new AllocationTemplateDetails.Line(
                    x.FundId,
                    x.FundName,
                    x.Sequence,
                    x.Type,
                    x.Amount,
                    x.Percent))]))];
    }
}
