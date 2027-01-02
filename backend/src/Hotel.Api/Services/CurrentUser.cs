using System.Security.Claims;

namespace Hotel.Api.Services;

public class CurrentUser
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";

    public static CurrentUser From(ClaimsPrincipal user)
    {
        CurrentUser current = new CurrentUser();
        current.Id = long.Parse(user.FindFirst("sub")!.Value);
        current.Name = user.FindFirst("name")?.Value ?? "";
        current.Role = user.FindFirst("role")?.Value ?? "";
        return current;
    }
}
