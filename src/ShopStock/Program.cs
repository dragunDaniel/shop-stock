using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShopStock;
using ShopStock.Components;

var builder = WebApplication.CreateBuilder(args);

var connectionString = Required("ConnectionStrings:Shop");
var password = Required("ShopPassword");

builder.Services.AddRazorComponents();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddDbContext<ShopDbContext>(options => options
    .UseSqlServer(connectionString)
    // Typing a name that is taken is not an error of the site. What nobody handles still reaches the log.
    .ConfigureWarnings(log => log.Ignore(CoreEventId.SaveChangesFailed, RelationalEventId.CommandError)));
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<IdentityUser>()
    .AddEntityFrameworkStores<ShopDbContext>()
    .AddSignInManager();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/entrar";
    // The phone of the shop stays signed in while someone uses it at least once a month.
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
});
builder.Services.AddScoped<ShopAccount>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<StockService>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/estado/500", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/estado/{0}", createScopeForStatusCodePages: true);
app.UseRequestLocalization("es-AR");
app.MapStaticAssets();
app.MapRazorComponents<App>();

// Not a form of the product page, because a lot leaves that page when it runs out: a second click on the
// same button would find no form to answer it.
app.MapPost("/productos/{productId:guid}/lotes/{lotId:guid}", async (
    Guid productId, Guid lotId, [FromForm] int units, StockService stock) =>
        units is < 0 or > Lot.MaxUnits ? Results.BadRequest()
        : await stock.SetUnitsAsync(productId, lotId, units) ? Results.LocalRedirect($"/productos/{productId}")
        : Results.NotFound())
    .RequireAuthorization();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ShopDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<ShopAccount>().EnsureAsync(password);
}

app.Run();

string Required(string key) =>
    builder.Configuration[key] is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Missing configuration value '{key}'.");
