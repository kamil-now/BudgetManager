// The tests of a class share a page and build on each other, so they run in the order they are declared.
[assembly: TestCaseOrderer("BudgetManager.E2E.DeclarationOrderer", "BudgetManager.E2E")]

// Every class runs its own browser; one per core leaves no CPU for the app under test and tests time out.
[assembly: CollectionBehavior(MaxParallelThreads = 3)]
