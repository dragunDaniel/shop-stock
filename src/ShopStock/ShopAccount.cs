using Microsoft.AspNetCore.Identity;

namespace ShopStock;

/// <summary>The only user: everyone in the shop shares it. Its password comes from the configuration.</summary>
public class ShopAccount(UserManager<IdentityUser> users)
{
    public const string UserName = "shop";

    public async Task EnsureAsync(string password)
    {
        var user = await users.FindByNameAsync(UserName);
        if (user is null)
        {
            Check(await users.CreateAsync(new IdentityUser(UserName), password));
        }
        else if (!await users.CheckPasswordAsync(user, password))
        {
            Check(await users.RemovePasswordAsync(user));
            Check(await users.AddPasswordAsync(user, password));
        }
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
