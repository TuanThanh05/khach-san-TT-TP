namespace Hotel.Api.Data;

public class AuditLog
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? UserId { get; set; }
    public string UserName { get; set; } = "";
    public string? UserEmail { get; set; }
    public string? Role { get; set; }
    public string Category { get; set; } = "";
    public bool IsBusiness { get; set; }
    public string Action { get; set; } = "";
    public string Result { get; set; } = "Succeeded";
    public string? EntityName { get; set; }
    public string? EntityId { get; set; }
    public string? Reason { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? RequestId { get; set; }
}
