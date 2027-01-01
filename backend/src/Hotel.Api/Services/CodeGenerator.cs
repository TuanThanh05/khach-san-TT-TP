using System.Security.Cryptography;

namespace Hotel.Api.Services;

public static class CodeGenerator
{
    private const string Characters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Create(string prefix, int length)
    {
        return prefix + RandomNumberGenerator.GetString(Characters, length);
    }
}
