# Development Guidelines

## Table of Contents
- [Structure](#structure)
- [Code Rules](#code-rules)
- [Tests](#tests)
- [Database](#database)
- [API & Application](#api--application)

## Structure

    Api            HTTP, session cookies, turning errors into status codes
    Application    one handler per thing a user can do, and the interfaces the reads use
    Domain         the model, and the interface the writes use
    Infrastructure database, session tokens, password hashing
    Common         the mediator, money, balances

`Api` depends on `Application` and `Infrastructure`; `Application` on `Domain`; `Infrastructure` on `Domain` and on `Application`, whose interfaces it implements. `Common` depends on nothing.

Controllers hold no logic. They take a command or query as the request body and hand it to the mediator, which finds the single handler registered for that type. Handlers are found by scanning the `Application` project at startup; the mediator is a minimal implementation of the pattern, not a library.

Exceptions thrown by a handler become status codes at the edge — 404 for not found, 422 for
bad values, 401 for not logged in, 403 for not yours, 409 for a conflict with an existing row. Anything else surfaces as a 500.

Data is read and written through one store of operations that work for any entity. A read those operations can't express has a class of its own that fetches the rows that read needs and nothing else - `LedgerFeedReader` returns a page of a ledger's feed - written next to the database code and named after the data it returns. One such class can feed more than one read, and such a read never becomes a method of the store. Handlers never touch the database context, the store never saves, and multi-row writes run inside a transaction. Reads still share the write model, so a ledger view loads all of its transactions before adding them up.

## Design decisions

- Handlers call save, and may call it more than once. The store never saves, so the handler decides what one write covers.
- The mediator is written by hand instead of taken from a library. It finds the single handler registered for a request type and calls it, which is all this project needs.
- There are no pipeline steps around a handler. Access is checked in the mediator, validation and transactions are plain code inside the handler, and request logging is middleware in the `Api`.
- There are no roles or permissions. Only a ledger has an owner column, every other row reaches it through its parent, and a request lists the rows the mediator has to check against the user of the session.

## Code Rules

1. Business logic lives on the domain type it is about, never in a handler.
2. A domain type enforces its own business logic; its callers never check it first.
3. The store holds only operations that work for any entity, and reads only entities or single values. A reader is needed only when such operations can't express the query; the shape it returns belongs to Application, not to Domain.
4. Code never saves a value that is always copied or calculated from other stored data.
5. Every stored id of another row is a foreign key.
6. The server never relies on a request for a value it already stores or can calculate.
7. One concept has one name, and one name means one concept, everywhere in the code.
8. Do not write a check that cannot fail.
9. Write a conversion or calculation once.
10. Delete what is unused: code, parameters, files, abstractions.
11. Before adding a type, search for an existing one for the same concept.
13. Code explains itself through its names and structure. Add a comment, `<summary>` included, only for what the code cannot express; never narrate what it does. A multi-line comment is a `/* */` block without a leading `*` on each line, and long lines are not wrapped.
14. A constant used by one class is private on that class; only constants shared by several classes go in `Domain/Constants`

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
- use navigation properties with `= null!`
- use collections with `= []`
- a reader is an interface in `Application/Interfaces` named after the data it returns, ending in `Reader`, and an implementation in `Infrastructure/Persistence/Readers`
- register the reader in `UseStore()` in `Infrastructure/Configuration/ServiceCollectionExtensions.cs`
- avoid using `SaveChangesAsync()` in `EntityStore` methods - saving should be invoked by command/query handler after all changes are applied (`SaveChangesAsync` then wraps all in single transaction)
- use explicit transactions for complex operations with `EntityStore.RunInTransactionAsync`
- bulk deletes (`EntityStore.ExecuteDeleteAsync`) run at once and clear the change tracker: call them inside `RunInTransactionAsync`, delete children before parents where the key is `Restrict`, and never use them on an entity with owned `Money` (`AccountTransaction`) - it goes with its parent through the cascade

### Migrations
- use Entity Framework Tools, pinned in `.config/dotnet-tools.json` (`dotnet tool restore`)
- from the repository root execute `dotnet ef migrations add [MigrationName] --context ApplicationDbContext --project src/BudgetManager.Infrastructure --startup-project src/BudgetManager.Api --verbose`
- never write or edit a migration's generated files (`.Designer.cs`, `ApplicationDbContextModelSnapshot.cs`) by hand - if `dotnet ef` cannot run, stop and ask; only the generated `Up`/`Down` may be adjusted, e.g. `defaultValue` for existing rows

## API & Application
- use commands/queries models as request models
- use DTOs as response models
- use `records` for commands/queries/DTOs
- controllers only check that the ids in the route and the body match
- handlers check only what no domain type enforces, with `ValidationExtensions` and `ValidationException`

### Authentication and authorization
- never authenticate or authorize in handlers - `RequestAuthorizer` does both for every request sent through the mediator
- every request needs a signed in user unless it implements `IAnonymousRequest`; `RequestAuthorizer` also checks on every such request that the user still exists (`Resource.Of<User>`), so a request of a deleted account gets `AuthenticationException` (401) - every test that sends authenticated requests needs a persisted user
- to guard a resource implement `IRequiresAccess` and list its `Resources`:
  - `Resource.Of<Ledger>(LedgerId)` - every entity declares where its owner is as `IAccessControlled<T>.OwnerSelector`, so the call is the same for a ledger and for anything owned through a parent
- a resource owned by somebody else and a resource that does not exist both give `AuthorizationException`
- handlers that need the current user read `ICurrentUserService.UserId`
- a request that declares neither is refused by `RequestAuthorizer`, and `RequestAccessDeclarationTests` fails on it; a create with no parent to check declares `IRequiresAccess` with an empty list
