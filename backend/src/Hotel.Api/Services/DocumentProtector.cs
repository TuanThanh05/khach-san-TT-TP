using System.Security.Cryptography;
using System.Text;

namespace Hotel.Api.Services;

public class DocumentProtector(IConfiguration config)
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public bool IsConfigured()
    {
        return ReadKey() != null;
    }

    public string Encrypt(string text)
    {
        byte[] plain = Encoding.UTF8.GetBytes(text);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] tag = new byte[TagSize];
        byte[] cipher = new byte[plain.Length];

        using AesGcm aes = new AesGcm(ReadKey()!, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);

        byte[] result = [.. nonce, .. tag, .. cipher];
        return Convert.ToBase64String(result);
    }

    public string Decrypt(string encrypted)
    {
        byte[] data = Convert.FromBase64String(encrypted);
        byte[] nonce = data[..NonceSize];
        byte[] tag = data[NonceSize..(NonceSize + TagSize)];
        byte[] cipher = data[(NonceSize + TagSize)..];
        byte[] plain = new byte[cipher.Length];

        using AesGcm aes = new AesGcm(ReadKey()!, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }

    private byte[]? ReadKey()
    {
        string? text = config["Document:Key"];
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        byte[] key = new byte[32];
        bool isValid = Convert.TryFromBase64String(text, key, out int length);
        return isValid && length == 32 ? key : null;
    }
}
