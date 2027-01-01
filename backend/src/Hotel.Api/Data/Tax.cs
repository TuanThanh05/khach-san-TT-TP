namespace Hotel.Api.Data;

public class Tax
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Percent { get; set; }
    public bool IsActive { get; set; }
}
