namespace Hotel.Api.Data;

public class RoomConditionLog
{
    public long Id { get; set; }
    public long RoomId { get; set; }
    public string Action { get; set; } = "";
    public bool IsFromHousekeeper { get; set; }
    public string? Reason { get; set; }
    public string OldCondition { get; set; } = "";
    public string NewCondition { get; set; } = "";
    public long UserId { get; set; }
    public string UserName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
