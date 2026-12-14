using Xunit.Abstractions;
using Xunit.Sdk;

namespace BudgetManager.E2E;

public class DeclarationOrderer : ITestCaseOrderer
{
    // The compiler numbers the methods of a class in the order they are declared.
    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases)
        where TTestCase : ITestCase =>
        testCases.OrderBy(testCase => ((IReflectionMethodInfo)testCase.TestMethod.Method).MethodInfo.MetadataToken);
}
