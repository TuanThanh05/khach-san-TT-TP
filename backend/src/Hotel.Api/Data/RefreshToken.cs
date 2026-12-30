namespace Hotel.Api.Data;

public class RefreshToken
{
    public long Id {get; set;}
    public long UserId {get; set; }
    public string SessionId {get; set;} = "";
    public string TokenHash {get; set;}="";
    public DateTime ExpireAt {get; set;}
    public DateTime? RevokeAt {get; set;}
    public DateTime CreateAT {get;set;}
}