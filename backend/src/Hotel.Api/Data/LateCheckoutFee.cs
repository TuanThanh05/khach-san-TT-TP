namespace Hotel.Api.Data;

public class LateCheckoutFee
{
    public int Id { get; set; }
    public int FromHour { get; set; }
    public int ToHour { get; set; }
    public int Percent { get; set; }
}
