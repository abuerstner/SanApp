using Microsoft.Playwright;

namespace SanApp.Web.Tests.Integration;

public sealed class MedicalDeviceCircuitReconnectTests
{
    [Fact]
    public async Task Medical_device_search_state_survives_short_circuit_disconnect()
    {
        var baseUrl = Environment.GetEnvironmentVariable("SANAPP_TEST_RECONNECT_BASE_URL");
        var email = Environment.GetEnvironmentVariable("SANAPP_TEST_RECONNECT_EMAIL");
        var password = Environment.GetEnvironmentVariable("SANAPP_TEST_RECONNECT_PASSWORD");
        if (string.IsNullOrWhiteSpace(baseUrl)
            || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(password))
        {
            Assert.Skip("Set SANAPP_TEST_RECONNECT_BASE_URL, SANAPP_TEST_RECONNECT_EMAIL and SANAPP_TEST_RECONNECT_PASSWORD to run the browser reconnect test.");
            return;
        }

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Channel = "msedge",
            Headless = true
        });
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();
        var baseAddress = baseUrl.TrimEnd('/');

        await page.GotoAsync($"{baseAddress}/account/login");
        await page.Locator("#login-email").FillAsync(email);
        await page.Locator("#login-password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("/account/login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 30_000 });

        if (page.Url.Contains("/account/change-bootstrap-password", StringComparison.OrdinalIgnoreCase))
        {
            var replacementPassword = Environment.GetEnvironmentVariable("SANAPP_TEST_RECONNECT_REPLACEMENT_PASSWORD");
            if (string.IsNullOrWhiteSpace(replacementPassword))
            {
                Assert.Skip("Set SANAPP_TEST_RECONNECT_REPLACEMENT_PASSWORD when the test account requires an initial password change.");
                return;
            }

            await page.Locator("#current-password").FillAsync(password);
            await page.Locator("#new-password").FillAsync(replacementPassword);
            await page.Locator("#confirm-password").FillAsync(replacementPassword);
            await page.GetByRole(AriaRole.Button, new() { Name = "Passwort ändern" }).ClickAsync();
            await page.WaitForURLAsync(url => !url.Contains("/account/change-bootstrap-password", StringComparison.OrdinalIgnoreCase),
                new PageWaitForURLOptions { Timeout = 30_000 });
        }

        var circuitSocketCount = 0;
        var firstCircuitSocket = new TaskCompletionSource<IWebSocket>(TaskCreationOptions.RunContinuationsAsynchronously);
        var circuitReconnected = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCircuitRoute = new TaskCompletionSource<(IWebSocketRoute Client, IWebSocketRoute Server)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var routedSocketCount = 0;
        await page.RouteWebSocketAsync("**/_blazor*", route =>
        {
            var server = route.ConnectToServer();
            if (Interlocked.Increment(ref routedSocketCount) == 1)
            {
                firstCircuitRoute.TrySetResult((route, server));
            }
        });
        page.WebSocket += (_, webSocket) =>
        {
            if (Uri.TryCreate(webSocket.Url, UriKind.Absolute, out var socketUri)
                && socketUri.AbsolutePath.EndsWith("/_blazor", StringComparison.OrdinalIgnoreCase))
            {
                if (Interlocked.Increment(ref circuitSocketCount) == 1)
                {
                    firstCircuitSocket.TrySetResult(webSocket);
                }
                else
                {
                    circuitReconnected.TrySetResult(true);
                }
            }
        };

        await page.GotoAsync($"{baseAddress}/medical-devices", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.NetworkIdle
        });
        var initialRoute = await firstCircuitRoute.Task.WaitAsync(
            TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        var initialSocket = await firstCircuitSocket.Task.WaitAsync(
            TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
        var search = page.GetByLabel("Suche");
        var searchValue = $"Reconnect-Probe-{Guid.NewGuid():N}";
        await search.FillAsync(searchValue);
        Assert.Equal(searchValue, await search.InputValueAsync());
        await search.PressAsync("Tab");
        await page.GetByText("Keine Medizinprodukte gefunden.", new() { Exact = true }).WaitForAsync();
        Assert.Equal(searchValue, await search.InputValueAsync());

        await initialRoute.Client.CloseAsync(new WebSocketRouteCloseOptions());
        await initialRoute.Server.CloseAsync(new WebSocketRouteCloseOptions());
        var disconnectDeadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (!initialSocket.IsClosed && DateTimeOffset.UtcNow < disconnectDeadline)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
        Assert.True(initialSocket.IsClosed, "Der Browser hat den Blazor-WebSocket beim Offline-Schalten nicht geschlossen.");

        await circuitReconnected.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.True(Volatile.Read(ref circuitSocketCount) >= 2, "Der Browser hat keine neue Blazor-Circuit-Verbindung aufgebaut.");
        Assert.Equal(searchValue, await search.InputValueAsync());
    }
}