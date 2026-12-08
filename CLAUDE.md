# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

@README.md
@GUIDELINES.md

`GUIDELINES.md` is the source of truth for code style, test layout, and database rules — read it before adding entities, handlers, or tests.

## Commands

Build/test target `BudgetManager.sln`, the only solution (all 8 projects).

```powershell
dotnet build BudgetManager.sln
dotnet test                                    # all tests
dotnet test tests/BudgetManager.UnitTests/BudgetManager.UnitTests.csproj
dotnet test --filter "FullyQualifiedName~CreateLedgerTests"
dotnet format                                  # applies .editorconfig; pre-commit hook runs it on staged .cs files
```

Run the API:

```powershell
dotnet run --project src/BudgetManager.Api        # http://localhost:5219, `/` redirects to `/scalar`
docker compose up -d --build                     # compose.yaml: dotnet watch in docker + postgres 17, needs .env (see .env.example); the one-shot `budget-manager-seed` service migrates and seeds test@example.com / testtest before the API starts
hooks/setup.ps1                                  # installs the git pre-commit hook
```

Demo data (`utils/DemoDataInitializer`, a console tool, not part of the API or its image; does nothing when the user exists already):

```powershell
dotnet run --project utils/DemoDataInitializer -- --ConnectionStrings:DefaultConnection "Host=localhost;Port=<DB_EXTERNAL_PORT>;Database=<DB_NAME>;Username=<DB_USER>;Password=<DB_PASSWORD>"
docker compose down -v                                    # wipe the dev database (and the seed with it)
```

`infra/` holds everything production (`infra/README.md`): the VM prepared by `infra/cloud-init.yaml`, on Hetzner created by Terraform in `infra/hetzner` (setup steps in its `README.md`); provider-specific files stay in the provider's folder. After `Run Tests` passes on `main`, `.github/workflows/deploy.yml` runs `infra/publish.sh` (images to GHCR) and `infra/deploy.sh` (`infra/compose.yaml` with Caddy for TLS, API, UI, postgres, on the server over SSH). The CI-independent logic belongs in those scripts, the workflow only maps triggers and secrets.

The app runs in production, so every schema change gets a new migration (`GUIDELINES.md` → Migrations) and an applied migration is never edited. Rows that exist when a column appears get their value in the migration that adds it.

## Architecture

Details beyond `README.md` and `GUIDELINES.md`:

**Mediator** (`BudgetManager.Common/Mediator.cs`, not MediatR): `IRequest<TResponse>` / `IRequestHandler<,>`, resolved via reflection from the DI container and registered by `UseMediator()`. `BudgetManager.Common` is a global using in Api and Application, so `IMediator`/`IRequest` need no import. `Mediator.Send` calls `IRequestAuthorizer` (`Application/Security/RequestAuthorizer`) before the handler.

**Exceptions map to status codes** in `ExceptionHandlingMiddleware`: `NotFoundException` 404, `ValidationException` 422, `AuthenticationException` 401, `AuthorizationException` 403. Nothing else is caught.

**Data access**: `IEntityStore` (`Domain/Interfaces`) is a generic facade over `ApplicationDbContext` for writes.

**Authorization**: `MapControllers().RequireAuthorization()` makes every endpoint authenticated (`AuthController` is `[AllowAnonymous]`). The credential is the HttpOnly `budget-manager.session` cookie: `SessionAuthenticationHandler` (`Api/Services`) hashes it and finds the `Sessions` row through `ISessionReader` on every request; a session ends `SessionSettings:LifetimeDays` after login, logout deletes its row. Every unsafe request also needs the `X-XSRF-TOKEN` header matching the `XSRF-TOKEN` cookie (`AntiforgeryTokenMiddleware` issues it on every response, `AntiforgeryValidationMiddleware` answers 400 without it); Data Protection keys persist in `DataProtection:KeysPath` when it is set. Only `Ledger` stores `OwnerId`; other entities declare the path to it as `IAccessControlled<T>.OwnerPath` (`Account` → `x.Ledger.OwnerId`, `AccountTransaction` → `x.Account.Ledger.OwnerId`).

**Demo data initializer** (`utils/DemoDataInitializer`): a console tool that builds its own DI container (`UsePostgreSQL` + `UseMediator`, no authentication setup), signs in as the user it creates and creates `test@example.com` / `testtest` with EUR-only data (two ledgers, three budgets each) only through mediator commands (user, ledgers with initial allocations, allocation templates, incomes, expenses paid from funds, transfers, allocations) inside one database transaction. The API does not reference it; in the dev compose stack it runs once as `budget-manager-seed` and the API waits for it. Its tests are in `tests/BudgetManager.IntegrationTests/Seeding`.

**Domain**: entities derive from `Entity` (Guid `Id` defaulted at construction, `CreatedAt`/`UpdatedAt`, identity equality). Money is a `Money(Amount, Currency)` record mapped as an EF owned type into `Amount`/`Currency` columns; multi-currency totals use `Balance : Dictionary<string, decimal>`, which drops zero entries.

**Persistence**: one `IEntityTypeConfiguration` per entity applied by assembly scan, `ConfigureEntity()` for the shared key setup. `ApplicationDbContext` stamps `CreatedAt`/`UpdatedAt` in both `SaveChanges` and `SaveChangesAsync`: `CreatedAt` on insert only when it is unset (`default`), so a preset time (an imported row) survives, `UpdatedAt` on every update.

**Constants** live in `Domain/Constants.cs`, including max lengths used by both validators and EF configuration.
