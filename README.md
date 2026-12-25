# Budget Manager

WORK IN PROGRESS

## The model

A user owns ledgers. A ledger holds accounts, where money actually sits, and budgets, which are plans for that money, split into funds.

A transaction adds or removes money from an account. A transfer is two transactions of one ledger, one negative and one positive, joined by a link row. A currency exchange has the same shape with a different currency on each side, so nothing in the system holds exchange rates.

Every amount carries its currency. Amounts in different currencies are never added together, so a balance is one total per currency rather than a single number.

Ledgers, accounts and budgets each have an owner. There are no roles; a user sees their own rows and nothing else.

## Documentation

1. [GUIDELINES.md](GUIDELINES.md) — commands, test layout, code style.
2. [infra/README.md](infra/README.md) — deployment, any VM.
3. [infra/hetzner/README.md](infra/hetzner/README.md) — creating the server on Hetzner.
4. [src/BudgetManager.UI/README.md](src/BudgetManager.UI/README.md) — the Angular UI.
