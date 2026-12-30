using System.Security.Cryptography;
using System.Security.Policy;
using System.Text;
using Hotel.Api.Data;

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

}