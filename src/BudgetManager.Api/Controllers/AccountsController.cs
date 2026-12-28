using BudgetManager.Application.Commands;
using BudgetManager.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetManager.Api.Controllers;

[Authorize]
public class AccountsController(IMediator mediator) : BaseController
{
    [HttpGet("{accountId}")]
    public async Task<ActionResult> GetAccount([FromRoute] Guid accountId)
    {
        var account = await mediator.Send(new GetAccountQuery(accountId));
        return Ok(account);
    }

    [HttpPost]
    public async Task<ActionResult> CreateAccount([FromBody] CreateAccountCommand request)
    {
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetAccount), new { accountId = id }, id);
    }

    [HttpPut("{accountId}")]
    public async Task<ActionResult> UpdateAccount([FromRoute] Guid accountId, [FromBody] UpdateAccountCommand request)
    {
        if (accountId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpPut("{accountId}/move")]
    public async Task<ActionResult> MoveAccount([FromRoute] Guid accountId, [FromBody] MoveAccountCommand request)
    {
        if (accountId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpPut("{accountId}/initialBalance/{transactionId}")]
    public async Task<ActionResult> UpdateInitialBalance([FromRoute] Guid accountId, [FromRoute] Guid transactionId, [FromBody] UpdateInitialBalanceCommand request)
    {
        if (accountId != request.AccountId || transactionId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpPost("{accountId}/transaction")]
    public async Task<ActionResult> CreateTransaction([FromRoute] Guid accountId, [FromBody] CreateExpenseCommand request)
    {
        if (accountId != request.AccountId)
        {
            return BadRequest();
        }
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetTransaction), new { accountId, transactionId = id }, id);
    }

    [HttpPost("{accountId}/income")]
    public async Task<ActionResult> CreateIncome([FromRoute] Guid accountId, [FromBody] CreateIncomeCommand request)
    {
        if (accountId != request.AccountId)
        {
            return BadRequest();
        }
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetTransaction), new { accountId, transactionId = id }, id);
    }

    [HttpPut("{accountId}/income/{transactionId}")]
    public async Task<ActionResult> UpdateIncome([FromRoute] Guid accountId, [FromRoute] Guid transactionId, [FromBody] UpdateIncomeCommand request)
    {
        if (accountId != request.AccountId || transactionId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpGet("{accountId}/transaction/{transactionId}")]
    public async Task<ActionResult> GetTransaction([FromRoute] Guid accountId, [FromRoute] Guid transactionId)
    {
        var transaction = await mediator.Send(new GetAccountTransactionQuery(accountId, transactionId));
        return Ok(transaction);
    }

    [HttpPut("{accountId}/transaction/{transactionId}")]
    public async Task<ActionResult> UpdateTransaction([FromRoute] Guid accountId, [FromRoute] Guid transactionId, [FromBody] UpdateExpenseCommand request)
    {
        if (accountId != request.AccountId || transactionId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{accountId}/transaction/{transactionId}")]
    public async Task<ActionResult> DeleteTransaction([FromRoute] Guid accountId, [FromRoute] Guid transactionId)
    {
        await mediator.Send(new DeleteAccountTransactionCommand(accountId, transactionId));
        return NoContent();
    }

    [HttpGet("{accountId}/transfer/{transferId}")]
    public async Task<ActionResult> GetTransfer([FromRoute] Guid accountId, [FromRoute] Guid transferId)
    {
        var transfer = await mediator.Send(new GetAccountTransferQuery(accountId, transferId));
        return Ok(transfer);
    }

    [HttpPost("{accountId}/transfer")]
    public async Task<ActionResult> CreateTransfer([FromRoute] Guid accountId, [FromBody] CreateAccountTransferCommand request)
    {
        if (accountId != request.AccountId)
        {
            return BadRequest();
        }
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetTransfer), new { accountId, transferId = id }, id);
    }

    [HttpPut("{accountId}/transfer/{transferId}")]
    public async Task<ActionResult> UpdateTransfer([FromRoute] Guid accountId, [FromRoute] Guid transferId, [FromBody] UpdateAccountTransferCommand request)
    {
        if (accountId != request.AccountId || transferId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpDelete("{accountId}/transfer/{transferId}")]
    public async Task<ActionResult> DeleteTransfer([FromRoute] Guid accountId, [FromRoute] Guid transferId)
    {
        await mediator.Send(new DeleteAccountTransferCommand(accountId, transferId));
        return NoContent();
    }

    [HttpPut("{accountId}/currencyExchange/{transferId}")]
    public async Task<ActionResult> UpdateCurrencyExchange([FromRoute] Guid accountId, [FromRoute] Guid transferId, [FromBody] UpdateCurrencyExchangeCommand request)
    {
        if (accountId != request.AccountId || transferId != request.Id)
        {
            return BadRequest();
        }
        await mediator.Send(request);
        return NoContent();
    }

    [HttpPost("{accountId}/currencyExchange")]
    public async Task<ActionResult> CreateCurrencyExchange([FromRoute] Guid accountId, [FromBody] CreateCurrencyExchangeCommand request)
    {
        if (accountId != request.AccountId)
        {
            return BadRequest();
        }
        var id = await mediator.Send(request);
        return CreatedAtAction(nameof(GetTransfer), new { accountId, transferId = id }, id);
    }
}
