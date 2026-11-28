using AdLedger.Specs.Infrastructure;
using Reqnroll;

namespace AdLedger.Specs;

[Binding]
public static class Hooks
{
    private static ApiFactory? _api;

    [BeforeTestRun]
    public static void BeforeTestRun()
    {
        SpecContext.Fixture = new SqlServerFixture();
        SpecContext.Fixture.InitializeAsync().AsTask().GetAwaiter().GetResult();

        _api = new ApiFactory(SpecContext.Fixture.AppConnection);
        SpecContext.Api = _api;
        SpecContext.Client = _api.CreateClient();
    }

    [AfterTestRun]
    public static void AfterTestRun()
    {
        _api?.Dispose();
        SpecContext.Client?.Dispose();
        SpecContext.Fixture?.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [BeforeScenario]
    public static void BeforeScenario()
    {
        CapturingLoggerProvider.Instance.Messages.Clear();
        SpecContext.Response = null;
    }
}
