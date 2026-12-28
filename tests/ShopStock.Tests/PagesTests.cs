using System.Net;

namespace ShopStock.Tests;

public class PagesTests(ShopFixture shop) : IClassFixture<ShopFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<string> ReadAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Token));

    private static async Task<string> OpenAsync(HttpClient browser, string url)
    {
        var response = await browser.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private static Task<HttpResponseMessage> SetUnitsAsync(HttpClient browser, Guid product, Guid lot, string units) =>
        browser.PostAsync($"/productos/{product}/lotes/{lot}", new FormUrlEncodedContent([new("units", units)]), Token);

    private async Task<(Guid Product, Lot Lot)> AddLotAsync(string name, int units = 12, int daysLeft = 100)
    {
        var id = (await shop.CallAsync(s => s.AddProductAsync(name, 0)))!.Value;
        await shop.CallAsync(s => s.AddLotAsync(id, units, s.Today.AddDays(daysLeft)));
        return (id, Assert.Single(await shop.CallAsync(s => s.FindLotsAsync(id))));
    }

    private Task<List<Lot>> LotsAsync(Guid product) => shop.CallAsync(s => s.FindLotsAsync(product));

    [Fact]
    public async Task From_a_new_product_to_its_last_unit()
    {
        var browser = await shop.SignedInAsync();
        var tomorrow = (await shop.CallAsync(s => Task.FromResult(s.Today))).AddDays(1);

        // It is added with spaces around the name, as phones like to do.
        var added = await ShopFixture.SubmitAsync(browser, "/productos/nuevo", "product",
            ("Input.Name", " Ñoquis de papá 500 g "), ("Input.Minimum", "10"));
        Assert.Equal(HttpStatusCode.Found, added.StatusCode);
        var page = "/" + added.Headers.Location!.OriginalString.Split("localhost/")[^1].TrimStart('/');
        Assert.Contains("No quedan unidades para vender", await OpenAsync(browser, page));

        var lotAdded = await ShopFixture.SubmitAsync(browser, page, "add-lot",
            ("Input.Units", "4"), ("Input.ExpiresOn", tomorrow.ToString("o")));
        Assert.Equal(HttpStatusCode.Found, lotAdded.StatusCode);

        var today = await OpenAsync(browser, "/");
        Assert.Contains(">Ñoquis de papá 500 g</a>", today);
        Assert.Contains("Vence mañana", today);
        Assert.Contains(tomorrow.ToString("dd'/'MM'/'yy"), today);
        Assert.Contains("El mínimo es 10", today);

        var product = Guid.Parse(page.Split('/')[^1]);
        var lot = Assert.Single(await LotsAsync(product));
        Assert.Equal(HttpStatusCode.Found, (await SetUnitsAsync(browser, product, lot.Id, "1")).StatusCode);
        Assert.Contains("Para vender: 1 unidad.", await OpenAsync(browser, page));

        // The last one was sold. The second click finds the lot gone, and that is not an error.
        Assert.Equal(HttpStatusCode.Found, (await SetUnitsAsync(browser, product, lot.Id, "0")).StatusCode);
        Assert.Equal(HttpStatusCode.Found, (await SetUnitsAsync(browser, product, lot.Id, "0")).StatusCode);
        Assert.Contains("No hay lotes cargados", await OpenAsync(browser, page));
    }

    [Fact]
    public async Task Product_can_be_renamed_but_not_to_a_taken_name()
    {
        var (product, _) = await AddLotAsync("Galletitas");
        await AddLotAsync("Alfajor");
        var browser = await shop.SignedInAsync();
        var url = $"/productos/{product}/editar";
        Assert.Contains("value=\"Galletitas\"", await OpenAsync(browser, url));

        var taken = await ShopFixture.SubmitAsync(browser, url, "product",
            ("Input.Name", "ALFAJOR"), ("Input.Minimum", "2"));
        Assert.Contains("Ya hay otro producto con ese nombre", await ReadAsync(taken));

        var saved = await ShopFixture.SubmitAsync(browser, url, "product",
            ("Input.Name", "Galletitas surtidas"), ("Input.Minimum", "2"));
        Assert.Equal(HttpStatusCode.Found, saved.StatusCode);
        Assert.Contains("<h1>Galletitas surtidas</h1>", await OpenAsync(browser, $"/productos/{product}"));
    }

    [Theory]
    [InlineData("   ", "1", "Escribí el nombre")]
    [InlineData("Producto inválido", "", "Escribí el mínimo")]
    [InlineData("Producto inválido", "-1", "El mínimo va de 0 a 99999")]
    [InlineData("Producto inválido", "100000", "El mínimo va de 0 a 99999")]
    [InlineData("Producto inválido", "dos", "")]
    public async Task Invalid_product_is_not_saved(string name, string minimum, string message)
    {
        var before = await shop.CallAsync(s => s.FindProductsAsync());

        var response = await ShopFixture.SubmitAsync(await shop.SignedInAsync(), "/productos/nuevo", "product",
            ("Input.Name", name), ("Input.Minimum", minimum));

        var html = await ReadAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("validation-message", html);
        Assert.Contains(message, html);
        Assert.Equal(before.Count, (await shop.CallAsync(s => s.FindProductsAsync())).Count);
    }

    [Fact]
    public async Task Name_longer_than_the_column_is_not_saved()
    {
        var response = await ShopFixture.SubmitAsync(await shop.SignedInAsync(), "/productos/nuevo", "product",
            ("Input.Name", new string('a', Product.MaxNameLength + 1)), ("Input.Minimum", "1"));

        Assert.Contains("El nombre puede tener hasta 100 caracteres", await ReadAsync(response));
    }

    [Theory]
    [InlineData("5", "", null, "marcá que no vence")]
    [InlineData("5", "2030-01-01", "True", "marcá que no vence")]
    // What a computer sends if someone writes only the last two digits of the year.
    [InlineData("5", "0027-01-02", null, "Revisá el año")]
    [InlineData("0", "2030-01-01", null, "Las unidades van de 1 a 99999")]
    [InlineData("", "2030-01-01", null, "Escribí cuántas unidades")]
    public async Task Invalid_lot_is_not_saved(string units, string expiresOn, string? neverExpires, string message)
    {
        var product = (await shop.CallAsync(s => s.AddProductAsync("Lote inválido", 0)))!.Value;
        (string, string)[] fields = [("Input.Units", units), ("Input.ExpiresOn", expiresOn)];

        var response = await ShopFixture.SubmitAsync(await shop.SignedInAsync(), $"/productos/{product}", "add-lot",
            neverExpires is null ? fields : [.. fields, ("Input.NeverExpires", neverExpires)]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, await ReadAsync(response));
        Assert.Empty(await LotsAsync(product));
    }

    [Fact]
    public async Task Lot_that_does_not_expire_has_to_say_so()
    {
        var product = (await shop.CallAsync(s => s.AddProductAsync("Encendedor", 0)))!.Value;
        var browser = await shop.SignedInAsync();

        var response = await ShopFixture.SubmitAsync(browser, $"/productos/{product}", "add-lot",
            ("Input.Units", "5"), ("Input.ExpiresOn", ""), ("Input.NeverExpires", "True"));

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Null(Assert.Single(await LotsAsync(product)).ExpiresOn);
        Assert.Contains("No vence", await OpenAsync(browser, $"/productos/{product}"));
    }

    [Fact]
    public async Task Second_delivery_with_the_same_date_says_what_to_do()
    {
        var (product, lot) = await AddLotAsync("Pan lactal");

        var response = await ShopFixture.SubmitAsync(await shop.SignedInAsync(), $"/productos/{product}", "add-lot",
            ("Input.Units", "6"), ("Input.ExpiresOn", lot.ExpiresOn!.Value.ToString("o")));

        Assert.Contains("Ya hay un lote con esa fecha", await ReadAsync(response));
        Assert.Equal(12, Assert.Single(await LotsAsync(product)).Units);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("100000")]
    [InlineData("doce")]
    [InlineData("")]
    public async Task Invalid_units_are_not_saved(string units)
    {
        var (product, lot) = await AddLotAsync("Unidades inválidas");

        var response = await SetUnitsAsync(await shop.SignedInAsync(), product, lot.Id, units);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("No se guardó nada", await ReadAsync(response));
        Assert.Equal(12, Assert.Single(await LotsAsync(product)).Units);
    }

    [Fact]
    public async Task What_does_not_exist_is_not_found()
    {
        var browser = await shop.SignedInAsync();
        var (product, _) = await AddLotAsync("Existe");

        var responses = new[]
        {
            await browser.GetAsync($"/productos/{Guid.NewGuid()}", Token),
            await browser.GetAsync($"/productos/{Guid.NewGuid()}/editar", Token),
            await browser.GetAsync("/no-existe", Token),
            await SetUnitsAsync(browser, product, Guid.NewGuid(), "5"),
        };

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Contains("no existe o ya se borró", await ReadAsync(response));
        }
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    [InlineData("Origin", "https://evil.example")]
    public async Task Form_sent_from_another_site_changes_nothing(string header, string value)
    {
        var (product, lot) = await AddLotAsync("Otro sitio");
        var browser = await shop.SignedInAsync();
        browser.DefaultRequestHeaders.Add(header, value);

        var units = await SetUnitsAsync(browser, product, lot.Id, "0");
        var rename = await ShopFixture.SubmitAsync(browser, $"/productos/{product}/editar", "product",
            ("Input.Name", "Cambiado"), ("Input.Minimum", "1"));

        Assert.Equal(HttpStatusCode.BadRequest, units.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rename.StatusCode);
        Assert.Equal(12, Assert.Single(await LotsAsync(product)).Units);
        Assert.Equal("Otro sitio", (await shop.CallAsync(s => s.FindProductAsync(product)))!.Name);
    }

    [Fact]
    public async Task Search_shows_only_what_matches()
    {
        await AddLotAsync("Dulce de leche");
        await AddLotAsync("Mermelada");
        var browser = await shop.SignedInAsync();

        var found = await OpenAsync(browser, "/productos?nombre=DULCE");
        Assert.Contains("Dulce de leche", found);
        Assert.DoesNotContain("Mermelada", found);

        // What someone types is shown as text, never as part of the page.
        var response = await browser.GetAsync("/productos?nombre=%3Cscript%3E", Token);
        Assert.DoesNotContain("<script>", await response.Content.ReadAsStringAsync(Token));
    }
}

/// <summary>Apart from the others, because it needs a shop without products.</summary>
public class FirstUseTests(ShopFixture shop) : IClassFixture<ShopFixture>
{
    [Fact]
    public async Task Empty_shop_says_where_to_start()
    {
        var token = TestContext.Current.CancellationToken;
        var browser = await shop.SignedInAsync();
        Assert.Contains("href=\"productos/nuevo\"", await browser.GetStringAsync("/", token));

        // With one product and nothing to do, the lists take the place of the first step.
        await shop.CallAsync(s => s.AddProductAsync("Fideos", 0));

        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/", token));
        Assert.Contains("Nada vence en los próximos 7 días", html);
        Assert.Contains("Ningún producto está por debajo de su mínimo", html);
    }
}
