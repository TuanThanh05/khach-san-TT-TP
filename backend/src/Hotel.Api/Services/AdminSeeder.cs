using Hotel.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
 
namespace Hotel.Api.Services;
 
public class AdminSeeder(UserManager<AppUser> userManager, HotelDbContext db, IConfiguration config)
{
    public async Task SeedAsync()
    {
        string? email = config["Admin:Email"];
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }
 
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM AspNetRoles WHERE Name = 'Admin' FOR UPDATE");
 
        IList<AppUser> admins = await userManager.GetUsersInRoleAsync("Admin");
        if (admins.Count > 0)
        {
            return;
        }
 
        AppUser? user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new AppUser();
            user.UserName = email;
            user.Email = email;
            user.EmailConfirmed = true;
            user.FullName = "Administrator";
 
            IdentityResult result = await userManager.CreateAsync(user);
            if (result.Succeeded == false)
            {
                throw new InvalidOperationException("Cannot create the admin account");
            }
        }
        else
        {
            user.EmailConfirmed = true;
            IList<string> roles = await userManager.GetRolesAsync(user);
            await userManager.RemoveFromRolesAsync(user, roles);
            await userManager.UpdateSecurityStampAsync(user);
        }
 
        await userManager.AddToRoleAsync(user, "Admin");
        await transaction.CommitAsync();
    }
}
 