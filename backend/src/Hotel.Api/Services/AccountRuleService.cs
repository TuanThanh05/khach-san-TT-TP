using Hotel.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class AccountRuleService(UserManager<AppUser> userManager, HotelDbContext db)
{
    public async Task<string> GetRoleAsync(AppUser user)
    {
        IList<string> roles = await userManager.GetRolesAsync(user);
        return roles.FirstOrDefault() ?? "Customer";
    }

    public bool CanLock(bool isAdmin, string targetRole)
    {
        if (targetRole == "Admin")
        {
            return false;
        }

        if (targetRole == "Manager")
        {
            return isAdmin;
        }

        return true;
    }

    public async Task<bool> HasActiveManagerAsync()
    {
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM AspNetRoles WHERE Name = 'Manager' FOR UPDATE");

        IList<AppUser> managers = await userManager.GetUsersInRoleAsync("Manager");
        foreach (AppUser manager in managers)
        {
            if (manager.LockReason == null)
            {
                return true;
            }
        }

        return false;
    }
}
