using System.Net;

namespace ShopStock.Tests;

public class SignInTests(ShopFixture shop) : IClassFixture<ShopFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/")]
    [InlineData("/productos")]
    [InlineData("/productos/nuevo")]
    [InlineData("/productos/3f0c1c1e-0000-0000-0000-000000000000")]
    [InlineData("/productos/3f0c1c1e-0000-0000-0000-000000000000/editar")]
    public async Task Without_a_session_every_page_asks_to_sign_in(string url)
    {
        var response = await shop.NewBrowser().GetAsync(url, Token);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.StartsWith("/entrar?", response.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task Without_a_session_nothing_can_be_changed()
    {
        var id = (await shop.CallAsync(s => s.AddProductAsync("Sin sesión", 1)))!.Value;
        await shop.CallAsync(s => s.AddLotAsync(id, 3, null));
        var lot = Assert.Single(await shop.CallAsync(s => s.FindLotsAsync(id)));
        var browser = shop.NewBrowser();

        var responses = new[]
        {
            await browser.PostAsync($"/productos/{id}/lotes/{lot.Id}",
                new FormUrlEncodedContent([new("units", "0")]), Token),
            await ShopFixture.SubmitAsync(browser, $"/productos/{id}", "add-lot",
                ("Input.Units", "9"), ("Input.ExpiresOn", "2030-01-01")),
            await ShopFixture.SubmitAsync(browser, $"/productos/{id}/editar", "product",
                ("Input.Name", "Cambiado"), ("Input.Minimum", "9")),
        };

        Assert.All(responses, r => Assert.StartsWith("/entrar?", r.Headers.Location!.PathAndQuery));
        Assert.Equal(3, Assert.Single(await shop.CallAsync(s => s.FindLotsAsync(id))).Units);
        Assert.Equal("Sin sesión", (await shop.CallAsync(s => s.FindProductAsync(id)))!.Name);
    }

    [Theory]
    [InlineData("/entrar", "/")]
    [InlineData("/entrar?ReturnUrl=%2Fproductos", "/productos")]
    [InlineData("/entrar?ReturnUrl=https%3A%2F%2Fevil.example", "/")]
    [InlineData("/entrar?ReturnUrl=%2F%2Fevil.example", "/")]
    public async Task Signing_in_leads_to_the_requested_page_of_the_site(string url, string destination)
    {
        var response = await ShopFixture.SignInAsync(shop.NewBrowser(), ShopFixture.Password, url);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(new Uri(new Uri("http://localhost"), destination),
            new Uri(new Uri("http://localhost"), response.Headers.Location!));
        // The phone stays signed in after the browser closes, and scripts cannot read the cookie.
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("expires=", cookie);
        Assert.Contains("httponly", cookie);
    }

    [Fact]
    public async Task Signing_out_ends_the_session()
    {
        var browser = await shop.SignedInAsync();
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/", Token)).StatusCode);

        await ShopFixture.SubmitAsync(browser, "/", "sign-out");

        Assert.Equal(HttpStatusCode.Found, (await browser.GetAsync("/", Token)).StatusCode);
    }
}

/// <summary>Apart from the others, because it changes the only password.</summary>
public class PasswordChangeTests(ShopFixture shop) : IClassFixture<ShopFixture>
{
    [Fact]
    public async Task Changing_the_password_signs_out_every_phone()
    {
        var phone = await shop.SignedInAsync();
        await shop.ChangePasswordAsync("Another-password-2");

        // The site checks it again half an hour after the phone signed in.
        shop.Clock.Advance(TimeSpan.FromMinutes(31));

        var today = await phone.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Found, today.StatusCode);
        var oldPassword = await ShopFixture.SignInAsync(shop.NewBrowser(), ShopFixture.Password);
        Assert.Equal(HttpStatusCode.OK, oldPassword.StatusCode);
    }
}

/// <summary>Apart from the others, because it locks the only account.</summary>
public class LockoutTests(ShopFixture shop) : IClassFixture<ShopFixture>
{
    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var signedIn = await shop.SignedInAsync();
        for (var i = 0; i < 5; i++)
        {
            var wrong = await ShopFixture.SignInAsync(shop.NewBrowser(), "not-the-password");
            var html = await wrong.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("incorrecta", html);
            Assert.DoesNotContain("not-the-password", html);
        }

        var response = await ShopFixture.SignInAsync(shop.NewBrowser(), ShopFixture.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Whoever was already signed in keeps working.
        var today = await signedIn.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, today.StatusCode);
    }
}
