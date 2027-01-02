# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

@README.md
@GUIDELINES.md

`GUIDELINES.md` is the source of truth for code style, test layout, and database rules. `IMPORTANT`: before you report any code change as done, check every changed line against the `GUIDELINES.md` and fix each violation. Never edit `GUIDELINES.md`; instructions you need to record go in this file.

## Commands

Run shell commands only in forms that match the allow list in `.claude/settings.json`: no `cd ... &&`, no pipes, use `--prefix` or full paths, and npm scripts instead of `npx`.

Build/test target `BudgetManager.sln`

```powershell
dotnet build BudgetManager.sln
dotnet test                                    # all tests, E2E included
dotnet test --filter "FullyQualifiedName!~BudgetManager.E2E"   # all tests but E2E
dotnet test tests/BudgetManager.UnitTests/BudgetManager.UnitTests.csproj
dotnet test --filter "FullyQualifiedName~CreateBudgetTests"
docker compose -f tests/BudgetManager.E2E/compose.yaml up -d --build   # E2E stack: UI :4300, API :5300, throwaway database
dotnet test tests/BudgetManager.E2E/BudgetManager.E2E.csproj   # E2E, needs the E2E stack
docker compose -f tests/BudgetManager.E2E/compose.yaml down    # stop the E2E stack, its database goes with it
pwsh tests/BudgetManager.E2E/bin/Debug/net10.0/playwright.ps1 install chromium   # once, after the first E2E build
dotnet format                                  # applies .editorconfig; pre-commit hook runs it on staged .cs files
```

Run only the tests a change affects, with `--filter`. Run the integration suite once, before reporting done. Leave the full E2E suite to CI. Before running E2E tests, wait until the UI answers on :4300.

Run the API:

```powershell
dotnet run --project src/BudgetManager.Api        # http://localhost:5219, `/` redirects to `/scalar`
docker compose up -d --build                     # compose.yaml: dotnet watch in docker + postgres 17, needs .env (see .env.example)
docker compose down -v                           # wipe the dev database
hooks/setup.ps1                                  # installs the git pre-commit hook
```

`infra/` holds everything production (`infra/README.md`): the VM prepared by `infra/cloud-init.yaml`, on Hetzner created by Terraform in `infra/hetzner` (setup steps in its `README.md`); provider-specific files stay in the provider's folder. After `Run Tests` passes on `main`, `.github/workflows/deploy.yml` runs `infra/publish.sh` (images to GHCR) and `infra/deploy.sh` (sends the tag, the registry login and the checksum of the server files over SSH to `infra/server/deploy.sh`, which starts `infra/compose.yaml` with Caddy for TLS, API, UI, postgres). `infra/server/` holds what runs on the server as root: `deploy.sh` is the only command the restricted `deploy` key may start, and it refuses to run when the server files differ from the commit; `setup.sh` and `harden-ssh.sh` set up the admin user, file ownership, security updates, the boot service and SSH. `infra/install.ps1` copies and runs them from the PC, again after every change to `infra/server/`, `compose.yaml`, `Caddyfile` or `infra/presets/`. The CI-independent logic belongs in those scripts, the workflow only maps triggers and secrets.

The app runs in production, so every schema change gets a new migration (`GUIDELINES.md` → Migrations) and an applied migration is never edited. Rows that exist when a column appears get their value in the migration that adds it.

## Architecture

Details beyond `README.md` and `GUIDELINES.md`:

**Mediator** (`BudgetManager.Common/Mediator.cs`, not MediatR): `IRequest<TResponse>` / `IRequestHandler<,>`, resolved via reflection from the DI container and registered by `UseMediator()`. `BudgetManager.Common` is a global using in Api and Application, so `IMediator`/`IRequest` need no import. `Mediator.Send` calls `IRequestAuthorizer` (`Application/Security/RequestAuthorizer`) before the handler.

**Exceptions map to status codes** in `ExceptionHandlingMiddleware`: `NotFoundException` 404, `ValidationException` and `DomainException` 422, `AuthenticationException` 401, `AuthorizationException` 403, `ConflictException` 409. Nothing else is caught.

**Configuration**: where the value of an API setting goes is in `GUIDELINES.md` → Configuration.

**Data access**: handlers use `IRepository` (`Application/Interfaces`), implemented by `Repository` (`Infrastructure/Persistence`) over `ApplicationDbContext`. A repository method saves its own changes. A write that can lower an account or fund balance takes `Repository.LockBudgetAsync` and saves through `SaveWithPositionsCoveredAsync`, which keeps the money of open positions; it also goes into the theory of `PositionCoverageTests`.

**Authorization**: `MapControllers().RequireAuthorization()` makes every endpoint authenticated (`AuthController` is `[AllowAnonymous]`). The credential is the HttpOnly `budget-manager.session` cookie: `SessionAuthenticationHandler` (`Api/Services`) hashes it and finds the `Sessions` row on every request; a session ends `SessionSettings:LifetimeDays` after login, logout deletes its row. Every unsafe request also needs the `X-XSRF-TOKEN` header matching the `XSRF-TOKEN` cookie (`AntiforgeryTokenMiddleware` issues it on every response, `AntiforgeryValidationMiddleware` answers 400 without it); Data Protection keys persist in `DataProtection:KeysPath` when it is set. Only `Budget` stores `OwnerId`; other entities declare how to reach it as `IAccessControlled<T>.OwnerSelector` (`Account` → `x.Budget.OwnerId`, `AccountTransaction` → `x.Account.Budget.OwnerId`).

**Domain**: entities derive from `Entity` (Guid `Id` defaulted at construction, `CreatedAt`/`UpdatedAt`, identity equality). A budget with a `SuccessorId` is closed and read-only: closing starts the successor with the active accounts, except the ones the request excludes, at their balances, the funds of the request (each may continue an active fund through `ContinuedFundId`) and the templates that use only continued funds. Every write path calls `Budget.EnsureOpen()` for the budget of the row really written, never the parent id of the request: inside `Budget` for account, fund and template changes, through `Repository.EnsureBudgetOpenAsync` for the rest. A new write command goes into `ClosedBudgetTests`, a reflection test fails without it. Deleting the successor sets `SuccessorId` to null in the database and reopens the budget. Money is a `Money(Amount, Currency)` record mapped as an EF owned type into `Amount`/`Currency` columns; multi-currency totals use `Balance`, a read-only dictionary of amounts by currency without the zero ones.

**Positions**: user-facing texts say "investment", code says `Position`. An `AccountTransaction` points to a position in two ways: `ClosedPosition` marks it as the booked closing result of that position, which is locked and changed only through the position; `Position` is the payer of a payout, and the income stays an ordinary one. `Position.EarlierPayouts` are payouts whose money is already in the initial balance, so they change no balance.

**Persistence**: one `IEntityTypeConfiguration` per entity applied by assembly scan, `ConfigureEntity()` for the shared key setup. `ApplicationDbContext` stamps `CreatedAt`/`UpdatedAt` in both `SaveChanges` and `SaveChangesAsync`: `CreatedAt` on insert only when it is unset (`default`), so a preset time (an imported row) survives, `UpdatedAt` on every update.

**User data file**: `GET /api/users/me/export` writes and `POST /api/users/me/import` reads `UserDataFileDTO` with one C# type per file version (`UserDataDTO` is version 1, the only one so far), a contract of its own that `UserDataExportMapper` and `UserDataImportMapper` in `Application/Mappers` translate to and from the entities. Never put an entity, a domain type or another DTO in it. Data that a user can see and that a new feature stores goes into the file too. New optional members are added to the newest version in place, so that a file without them still imports. A change that would break or reinterpret older files adds a new type with a conversion to the newest type, a case in the version switch of `ImportUserDataHandler` and a new version written by the export mapper; the validator and the import mapper work on the newest type only, and the types of released versions stay. Import restores entities with the `Restore` factories, which keep stored amounts instead of recomputing them.
