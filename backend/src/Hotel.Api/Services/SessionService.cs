using System.Security.Cryptography;
using System.Security.Policy;
using System.Text;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;
using Mysqlx.Resultset;

namespace Hotel.Api.Services;

public class SessionService(HotelDbContext db)
{
    public async Task<string> CreateAsync(long userId, string sessionId)
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(32);
        string token = Convert.ToHexString(bytes);

        RefreshToken row = new RefreshToken();
        row.UserId = userId;
        row.SessionId = sessionId;
        row.TokenHash = Hash(token);
        row.CreateAT = DateTime.UtcNow;
        row.ExpireAt = DateTime.UtcNow.AddDays(7);
        
        db.RefreshToken.Add(row);
        await db.SaveChangesAsync();

        return token;
    }

    public static string Hash(string token)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash);
    }

    public async Task<RefreshToken?> UseAsync(string token)
    {
        string hash = Hash(token);
        RefreshToken? row = await db.RefreshToken.FirstOrDefaultAsync(x => x.TokenHash == hash);
        if (row == null || row.ExpireAt < DateTime.UtcNow)
        {
            return null;
        }
        if (row.RevokeAt != null)
        {
            if (row.RevokeAt < DateTime.UtcNow.AddSeconds(-10))
            {
                await RevokeSessionAsync(row.SessionId);
            }
            return null;
        }

        int changed = await db.RefreshToken.Where(x => x.Id == row.Id && x.RevokeAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokeAt, DateTime.UtcNow));

        if (changed == 0)
        {
            return null;
        }
        return row;
    }

    public async Task RevokeSessionAsync(string sessionId)
    {
        List<RefreshToken> rows = await db.RefreshToken.Where(x => x.SessionId == sessionId && x.RevokeAt == null).ToListAsync();
        foreach (RefreshToken row in rows)
        {
            row.RevokeAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync();
    }

    public async Task RevokeAllAsync(long userId)
    {
        List<RefreshToken> rows = await db.RefreshToken.Where(x => x.UserId == userId && x.RevokeAt == null).ToListAsync();
        foreach(RefreshToken row in rows)
        {
            row.RevokeAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();

    }

    public async Task LogoutAsync(string token)
    {   
        string tokenHash = Hash(token);
        RefreshToken? row = await db.RefreshToken.FirstOrDefaultAsync(x => x.TokenHash == tokenHash);
        if (row != null)
        {
            await RevokeSessionAsync(row.SessionId);
        }
    }

}