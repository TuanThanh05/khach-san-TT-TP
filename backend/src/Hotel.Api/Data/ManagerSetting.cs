namespace Hotel.Api.Data;

public class ManagerSetting
{
    public int Id { get; set; }
    public int TotalRooms { get; set; }
    public bool AutoStartMaintenance { get; set; }
    public bool AutoEndMaintenance { get; set; }
}
