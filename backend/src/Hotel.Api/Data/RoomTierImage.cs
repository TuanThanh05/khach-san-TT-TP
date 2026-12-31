namespace Hotel.Api.Data;

public class RoomTierImage
{
    public long Id { get; set; }
    public long RoomTierId { get; set; }
    public string Url { get; set; } = "";
    public string PublicId { get; set; } = "";
    public int SortOrder { get; set; }
}
