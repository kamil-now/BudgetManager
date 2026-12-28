# Development Guidelines

## Table of Contents
- [Structure](#structure)
- [Design decisions](#design-decisions)
- [Code Rules](#code-rules)
- [AI](#ai)
- [Tests](#tests)
- [Database](#database)
- [API & Application](#api--application)

## Structure

`Api` depends on `Application` and `Infrastructure`; `Application` on `Domain`; `Infrastructure` on `Domain` and on `Application`, whose interfaces it implements. `Common` depends on nothing.

## Design decisions

- The mediator is written by hand instead of taken from a library. It finds the single handler registered for a request type and calls it, which is all this project needs.
- There are no pipeline steps around a handler. Access is checked in the mediator, validation and transactions are plain code inside the handler, and request logging is middleware in the `Api`.
- There are no roles or permissions. Only a budget has an owner column, every other row reaches it through its parent, and a request lists the rows the mediator has to check against the user of the session.

## Code Rules

1. Server should never rely on a request for a value it already stores or can calculate.
2. No unused code, parameters, files, abstractions.
3. Code should explain itself through its names and structure. Add a comment or `<summary>`, only for what the code cannot express; never narrate what it does. A multi-line comment is a `/* */` block without a leading `*` on each line, and do not wrap long comment lines - configure your IDE to do it for you.
4. A constant used by one class is private on that class. Constants shared by several classes go in `Domain/Constants`
5. Always use the simplest type construct that can possibly express your code.

## AI

Code style, conventions and other instructions targeted specifically at AI should be kept in the CLAUDE.md or with relevant skills.

## Tests
To run tests go to `/tests` and run `dotnet test -l "console;verbosity=detailed"`
Integration tests need Docker running - they start a `postgres:17` container (`TestDatabase`) and give each fixture its own migrated database on it.

`xUnit` with `Shouldly` and `NSubstitute`

`Arrange, Act, Assert` pattern and `Theory` for parameterized tests.

`MethodName_WhenCondition_ShouldResult`

*Try to avoid tests with multiple conditions/results - prefer testing one logical outcome per test*

 `MethodName_WhenConditionA_Or_ConditionB_ShouldResultA_And_ResultB`

### Unit tests
Only where it makes sense, no test fixtures, no database, no dependency injection, **keep it simple**.

### Application integration tests
- **test all commands and queries - should provide the most coverage**
- `ApplicationFixture` (containerised postgres, mediator, limited DI)
  
### API integration tests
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
- the tests of a class share one page and build on each other in declaration order; its fixture sets the page up (`BudgetFixture`, `EmptyBudgetFixture`, `UserFixture` or a nested `PageFixture`)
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
- use navigation properties with `= null!`
- use collections with `= []`

### Migrations
- use Entity Framework Tools, pinned in `.config/dotnet-tools.json` (`dotnet tool restore`)
- from the repository root execute `dotnet ef migrations add [MigrationName] --context ApplicationDbContext --project src/BudgetManager.Infrastructure --startup-project src/BudgetManager.Api --verbose`
- never write or edit a migration's generated files (`.Designer.cs`, `ApplicationDbContextModelSnapshot.cs`) by hand - if `dotnet ef` cannot run, stop and ask; only the generated `Up`/`Down` may be adjusted, e.g. `defaultValue` for existing rows

## API & Application
- use commands/queries models as request models
- use DTOs as response models
- a DTO used only inside one other DTO is nested in it, without the `DTO` suffix (`DemoDTO.User`)
- use `records` for commands/queries/DTOs
- controllers only check that the ids in the route and the body match
- handlers check only what no domain type enforces, with `ValidationExtensions` and `ValidationException`

**Configuration**

API setting is any value the API reads through `IConfiguration` or `IOptions`, except the environment name (`ASPNETCORE_ENVIRONMENT`) and the URL it listens on.

| Value | Place |
|---|---|
| the same in every environment | `src/BudgetManager.Api/appsettings.json`, and nowhere else |
| for the API started on the developer's machine outside docker | `src/BudgetManager.Api/appsettings.Development.json` |
| for the integration tests | `src/BudgetManager.Api/appsettings.Test.json`; a value known only when the tests run (a container's connection string, a temporary folder) is set by the fixture |
| for the API in a container, when it differs from the `appsettings` files | `environment` of the API service in that stack's compose file: `compose.yaml` (development), `tests/BudgetManager.E2E/compose.yaml` (E2E), `infra/compose.yaml` (production) |
| a production secret | `.env` on the server, passed on by `infra/compose.yaml`; never in a committed file |

- An environment variable overrides the `appsettings` files. `Section__Key` in a compose file is `Section:Key` in the `appsettings` files.
- `src/BudgetManager.Api/Properties/launchSettings.json` sets only `ASPNETCORE_ENVIRONMENT` and `applicationUrl`. Never add an API setting to it.
- `.vscode/launch.json` only says what VS Code can start. Never add an API setting to it.


### Authentication and authorization
- never authenticate or authorize in handlers - `RequestAuthorizer` does both for every request sent through the mediator
- every request needs a signed in user unless it implements `IAnonymousRequest`; `RequestAuthorizer` also checks on every such request that the user still exists (`Resource.Of<User>`), so a request of a deleted account gets `AuthenticationException` (401) - every test that sends authenticated requests needs a persisted user
- to guard a resource implement `IRequiresAccess` and list its `Resources`:
  - `Resource.Of<Budget>(BudgetId)` - every entity declares where its owner is as `IAccessControlled<T>.OwnerSelector`, so the call is the same for a budget and for anything owned through a parent
- a resource owned by somebody else and a resource that does not exist both give `AuthorizationException`
- handlers that need the current user read `ICurrentUserService.UserId`
- a request that declares neither is refused by `RequestAuthorizer`, and `RequestAccessDeclarationTests` fails on it; a create with no parent to check declares `IRequiresAccess` with an empty list
