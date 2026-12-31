using Microsoft.AspNetCore.Identity;

namespace Hotel.Api.Data;

public class AppUser : IdentityUser<long>
{
    public string FullName { get; set; } = "";
    public string? LockReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
