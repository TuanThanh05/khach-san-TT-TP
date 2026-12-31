using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class SettingService(HotelDbContext db)
{
    public async Task<Setting> GetAsync()
    {
        return await db.Setting.FirstAsync(x => x.Id == 1);
    }

    public async Task<ManagerSetting> GetManagerAsync()
    {
        return await db.ManagerSetting.FirstAsync(x => x.Id == 1);
    }

    public async Task LockManagerAsync()
    {
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM ManagerSetting WHERE Id = 1 FOR UPDATE");
    }
}
