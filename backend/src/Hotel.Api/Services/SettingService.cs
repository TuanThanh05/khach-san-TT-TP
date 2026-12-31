using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class SettingService(HotelDbContext db)
{
    public async Task<Setting> GetAsync()
    {
        return await db.Setting.FirstAsync(x => x.Id == 1);
    }
}
