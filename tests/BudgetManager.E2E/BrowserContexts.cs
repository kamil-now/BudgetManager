namespace BudgetManager.E2E;

// Amounts and dates render with the browser locale: it is pinned so the assertions are stable.
public static class BrowserContexts
{
    public static BrowserNewContextOptions Desktop(string locale = "en-US") => new()
    {
        BaseURL = Constants.BaseUrl,
        Locale = locale,
        ViewportSize = new() { Width = 1280, Height = 900 },
    };

    public static BrowserNewContextOptions Phone() => new()
    {
        BaseURL = Constants.BaseUrl,
        Locale = "en-US",
        ViewportSize = new() { Width = 393, Height = 852 },
        DeviceScaleFactor = 3,
        IsMobile = true,
        HasTouch = true,
    };
}
