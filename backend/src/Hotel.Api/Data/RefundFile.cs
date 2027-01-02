namespace Hotel.Api.Data;

public class RefundFile
{
    public long Id { get; set; }
    public long RefundRequestId { get; set; }
    public RefundRequest? RefundRequest { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public int Size { get; set; }
    public byte[] Content { get; set; } = [];
    public DateTime CreatedAt { get; set; }
}
