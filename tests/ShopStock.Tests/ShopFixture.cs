using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ShopStock.Tests;

/// <summary>The real website with its own database. The day does not change while the tests run.</summary>
public sealed class ShopFixture(SqlServerFixture sqlServer) : IAsyncLifetime
{
    public const string Password = "Shop-password-1";

    private WebApplicationFactory<StockService> _shop = null!;

    public FrozenClock Clock { get; } = new(DateTimeOffset.UtcNow);

    public ValueTask InitializeAsync()
    {
        _shop = new WebApplicationFactory<StockService>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Shop", sqlServer.NewDatabase());
            host.UseSetting("ShopPassword", Password);
            host.UseSetting("Logging:LogLevel:Default", "None");
            host.UseEnvironment("Production");
            host.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
        });
        return ValueTask.CompletedTask;
    }

    public async Task<T> CallAsync<T>(Func<StockService, Task<T>> call)
    {
        await using var scope = _shop.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<StockService>());
    }

    /// <summary>What the site does when it starts with another password.</summary>
    public async Task ChangePasswordAsync(string password)
    {
        await using var scope = _shop.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ShopAccount>().EnsureAsync(password);
    }

    /// <summary>A browser with its own cookies. It does not follow redirects, so the tests can see them.</summary>
    public HttpClient NewBrowser() => _shop.CreateClient(new() { AllowAutoRedirect = false });

    public async Task<HttpClient> SignedInAsync()
    {
        var browser = NewBrowser();
        var response = await SignInAsync(browser, Password);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        return browser;
    }

    public static Task<HttpResponseMessage> SignInAsync(HttpClient browser, string password, string url = "/entrar") =>
        SubmitAsync(browser, url, "login", ("Input.Password", password));

    public static Task<HttpResponseMessage> SubmitAsync(
        HttpClient browser, string url, string form, params (string Name, string Value)[] fields) =>
        browser.PostAsync(url, new FormUrlEncodedContent(
            fields.Append(("_handler", form)).ToDictionary(f => f.Item1, f => f.Item2)));

    public async ValueTask DisposeAsync() => await _shop.DisposeAsync();
}
