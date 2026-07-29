using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using ToggleVault.Infrastructure.Interfaces;

namespace ToggleVault.Infrastructure.Services;

public class AesSecretEncryptionService : ISecretEncryptionService
{
    private readonly byte[] _masterKey;

    public AesSecretEncryptionService(IConfiguration configuration)
    {
        // Fetch 256-bit (32 byte) master key from configuration or user secrets
        string? keyString = configuration["Security:MasterEncryptionKey"];
        if (string.IsNullOrWhiteSpace(keyString))
        {
            throw new InvalidOperationException("MasterEncryptionKey is not configured in Security settings.");
        }

        // Convert key or hash it to guarantee exactly 32 bytes
        _masterKey = SHA256.HashData(Encoding.UTF8.GetBytes(keyString));
    }

    public string Encrypt(string plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText)) return string.Empty;

        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);

        // Generate a fresh 12-byte Nonce (IV) for AES-GCM
        // Nonce MUST be unique for every encryption with the same key!
        byte[] nonce = new byte[12];
        RandomNumberGenerator.Fill(nonce);

        byte[] cipherBytes = new byte[plainBytes.Length];
        byte[] tag = new byte[16]; // 128-bit authentication tag

        using AesGcm aesGcm = new(_masterKey, tagSizeInBytes: 16);
        aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag);

        // Combine Nonce + Tag + Ciphertext into a single payload buffer
        byte[] result = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, result, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, result, nonce.Length + tag.Length, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    public string Decrypt(string ciphertext)
    {
        if (string.IsNullOrWhiteSpace(ciphertext)) return string.Empty;

        // Allocate exact maximum buffer needed for Base64 decoding.
        Span<byte> buffer = stackalloc byte[ciphertext.Length];
        if (!Convert.TryFromBase64String(ciphertext, buffer, out int bytesWritten))
        {
            return string.Empty; // Invalid Base64 string
        }

        Span<byte> fullPayload = buffer[..bytesWritten];

        if (fullPayload.Length < 28) // Minimum required size: 12 (nonce) + 16 (tag)
        {
            throw new CryptographicException("Invalid ciphertext payload size.");
        }

        // Extract slices using C# range indexing (zero heap allocation)
        ReadOnlySpan<byte> nonce = fullPayload[..12];
        ReadOnlySpan<byte> tag = fullPayload[12..28];
        ReadOnlySpan<byte> cipherBytes = fullPayload[28..];

        byte[] decryptedBytes = new byte[cipherBytes.Length];

        try
        {
            using AesGcm aesGcm = new(_masterKey, tagSizeInBytes: 16);
            aesGcm.Decrypt(nonce, cipherBytes, tag, decryptedBytes);
            
            return Encoding.UTF8.GetString(decryptedBytes);
        }
        catch (CryptographicException)
        {
            // Catches tag validation failures (tampered payload or wrong master key)
            return string.Empty;
        }
    }
}