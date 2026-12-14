# Development Guidelines

## Table of Contents
- [Code Style](#code-style)
- [Tests](#tests)
- [Database](#database)
- [API & Application](#api--application)

## Code Style

- use `Constants Class` pattern for constants
- add a comment only when it is strictly necessary to explain something the code cannot express on its own - do not narrate what the code already says. When a multi-line comment is warranted, use a `/* */` block without a leading `*` on each line. Do not wrap long lines.
- use `Arrange, Act, Assert` pattern
- use `Theory` for parameterized tests

## Tests
To run tests go to `/tests` and run `dotnet test -l "console;verbosity=detailed"`
Integration tests need Docker running - they start a `postgres:17` container (`TestDatabase`) and give each fixture its own migrated database on it.

`xUnit` with `Shouldly` and `NSubstitute`

`MethodName_WhenCondition_ShouldResult`

*Try to avoid tests with multiple conditions/results - prefer testing one logical outcome per test*

 `MethodName_WhenConditionA_Or_ConditionB_ShouldResultA_And_ResultB`

### Unit tests
Only where it makes sense, no test fixtures, no database, no dependency injection, **keep it simple**.

### Application integration tests
- **test all commands and queries - should provide the most coverage**
- `ApplicationFixture` (containerised postgres, mediator, limited DI)
  
### API integration tests
- **test all endpoints** - one success test each
- test only what the Application tests cannot catch: routing, binding, serialization, cookies, antiforgery, rate limiting
- 401 for every endpoint comes from `AuthTests`, do not add one per endpoint
- one test per status code mapping (403, 404, 409, 422); the cases behind them belong to the Application tests
- `ApiFixture` (`Program.cs` setup with the `ApplicationDbContext` pointed at a containerised postgres, full DI),
- the client signs in through the session cookie: `BrowserCookieHandler` keeps the cookies and sends the antiforgery header as the UI does, `SignOut()` clears them

### Persistence integration tests
- **test the most important entities dependencies and constraints**,
- test `ApplicationDbContext` only
- `PersistenceFixture` (containerised postgres)

### E2E tests
- Playwright .NET (chromium) through the UI only, against the stack of `tests/BudgetManager.E2E/compose.yaml`, never the dev stack - its database lives in memory and is gone on `down`
- the tests of a class share one page and build on each other in declaration order; its fixture sets the page up (`LedgerFixture`, `EmptyLedgerFixture`, `UserFixture` or a nested `PageFixture`)
- a class deriving from `PageTest` gets a fresh page per test

### Tests coverage report
To get proper full coverage report delete old report files before running dotnet test `Get-ChildItem -Recurse -Filter "coverage.cobertura.xml" | Remove-Item`.

Then run `dotnet test --settings coverlet.runsettings`

Merged code coverage report can be generated using `dotnet-reportgenerator-globaltool`:
- if not yet installed run `dotnet tool install -g dotnet-reportgenerator-globaltool`
- to get merged report run `reportgenerator -reports:**/coverage.cobertura.xml -targetdir:./coveragereport -reporttypes:Html`
- then full report should be available in `/coverage/index.html`


## Database
- use code-first migrations (postgres with Npgsql)
- create configuration file for each new entity
- use required properties with `required` keyword
- use navigation properties with `= null!`
- use collections with `= []`
- in command handlers use `EntityStore` for database operations
- for a query write a reader: an interface in `Application/Interfaces` named after the data it returns, ending in `Reader`, and an implementation in `Infrastructure/Persistence/Readers` - never add read methods to `EntityStore`
- register the reader in `UseStore()` in `Infrastructure/Configuration/ServiceCollectionExtensions.cs`
- avoid using `SaveChangesAsync()` in `EntityStore` methods - saving should be invoked by command/query handler after all changes are applied (`SaveChangesAsync` then wraps all in single transaction)
- use explicit transactions for complex operations with `EntityStore.RunInTransactionAsync`
- bulk deletes (`ExecuteDeleteAsync`, as in `EntityStore.DeleteUserAsync`) run at once and skip the change tracker: call them inside `RunInTransactionAsync`, delete children before parents where the key is `Restrict`, clear the change tracker afterwards, and never use them on entities with owned `Money` (`AccountTransaction`, `FundTransaction`) - those go with their parent through the cascade

### Migrations
- use Entity Framework Tools, pinned in `.config/dotnet-tools.json` (`dotnet tool restore`)
- from the repository root execute `dotnet ef migrations add [MigrationName] --context ApplicationDbContext --project src/BudgetManager.Infrastructure --startup-project src/BudgetManager.Api --verbose`
- never write or edit a migration's generated files (`.Designer.cs`, `ApplicationDbContextModelSnapshot.cs`) by hand - if `dotnet ef` cannot run, stop and ask; only the generated `Up`/`Down` may be adjusted, e.g. `defaultValue` for existing rows

## API & Application
- use commands/queries models as request models
- use DTOs as response models
- use `records` for commands/queries/DTOs
- avoid request validation in controllers 
- validate all commands/queries in handlers
- use `ValidationException` with `ValidationExtensions`

### Authentication and authorization
- never authenticate or authorize in handlers - `RequestAuthorizer` does both for every request sent through the mediator
- every request needs a signed in user unless it implements `IAnonymousRequest`; `RequestAuthorizer` also checks on every such request that the user still exists (`Resource.Of<User>`), so a request of a deleted account gets `AuthenticationException` (401) - every test that sends authenticated requests needs a persisted user
- to guard a resource implement `IRequiresAccess` and list its `Resources`:
  - `Resource.Of<Ledger>(LedgerId)` - every entity declares where its owner is as `IAccessControlled<T>.OwnerPath`, so the call is the same for a ledger and for anything owned through a parent
- a resource owned by somebody else and a resource that does not exist both give `AuthorizationException`
- handlers that need the current user read `ICurrentUserService.UserId`
- a request that declares neither is refused by `RequestAuthorizer`, and `RequestAccessDeclarationTests` fails on it; a create with no parent to check declares `IRequiresAccess` with an empty list
