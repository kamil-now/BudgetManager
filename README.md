# Budget Manager

WORK IN PROGRESS

## The model

A user owns budgets. A budget holds accounts, where money actually sits, and funds, which are plans for that money.

A transaction adds or removes money from an account. A transfer is two transactions of one budget, one negative and one positive, joined by a link row. A currency exchange has the same shape with a different currency on each side, so nothing in the system holds exchange rates.

Closing a budget starts a new one that continues it: the same active accounts with their current balances as initial balances, the active funds, which the user can rename, remove or add to, and the allocation templates that use only funds kept from the closed budget. The closed budget cannot be changed any more until the new one is deleted.

Every amount carries its currency. Amounts in different currencies are never added together, so a balance is one total per currency rather than a single number.

Budgets own accounts and funds; each budget has an owner. There are no roles; a user sees their own rows and nothing else.

## Documentation

1. [GUIDELINES.md](GUIDELINES.md) — commands, test layout, code style.
2. [infra/README.md](infra/README.md) — deployment, any VM.
3. [infra/hetzner/README.md](infra/hetzner/README.md) — creating the server on Hetzner.
4. [src/BudgetManager.UI/README.md](src/BudgetManager.UI/README.md) — the Angular UI.
