using System.Security.Claims;
using System.Text;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hotel.Api.Auth;

public class TokenService(IConfiguration config)
{
    public string Create(AppUser user, IList<string> roles)
    {
        List<Claim> claims = GetClaims(user, roles);
        return Sign(claims, 15);
    }

    public string CreateConfirmed(AppUser user, IList<string> roles)
    {
        List<Claim> claims = GetClaims(user, roles);
        claims.Add(new Claim("confirmed", "yes"));
        return Sign(claims, 10);
    }

    private static List<Claim> GetClaims(AppUser user, IList<string> roles)
    {
        List<Claim> claims = new List<Claim>();
        claims.Add(new Claim("sub", user.Id.ToString()));
        claims.Add(new Claim("email", user.Email!));
        claims.Add(new Claim("name", user.FullName));
        claims.Add(new Claim("stamp", SessionService.Hash(user.SecurityStamp!)));

        foreach (string role in roles)
        {
            claims.Add(new Claim("role", role));
        }

        return claims;
    }

    private string Sign(List<Claim> claims, int minutes)
    {
        SymmetricSecurityKey key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));

        SecurityTokenDescriptor descriptor = new SecurityTokenDescriptor();
        descriptor.Subject = new ClaimsIdentity(claims);
        descriptor.Issuer = config["Jwt:Issuer"];
        descriptor.Audience = config["Jwt:Audience"];
        descriptor.Expires = DateTime.UtcNow.AddMinutes(minutes);
        descriptor.SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
