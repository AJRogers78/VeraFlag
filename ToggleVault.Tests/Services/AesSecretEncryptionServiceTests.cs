using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using ToggleVault.Infrastructure.Services;
using Xunit;

namespace ToggleVault.Tests.Services;

public class AesSecretEncryptionServiceTests
{
    private readonly AesSecretEncryptionService _service;

    public AesSecretEncryptionServiceTests()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:MasterEncryptionKey"] = "Test_Master_Key_123456789012345"
            })
            .Build();

        _service = new AesSecretEncryptionService(configuration);
    }

    // Happy Path
    [Fact]
    public void EncryptAndDecrypt_ReturnsOriginalPlainText()
    {
        string original = "postgres://admin:secretPass123@localhost:5432/db";

        string cipherText = _service.Encrypt(original);
        Assert.NotEqual(original, cipherText);

        string decrypted = _service.Decrypt(cipherText);
        Assert.Equal(original, decrypted);
    }

    // Happy Path
    [Fact]
    public void Encrypt_ProducesDifferentCipherText_FromSameInput()
    {
        // Unique nonces ensure different ciphertexts for identical inputs
        string plainText = "my_api_key_secret";

        string cipher1 = _service.Encrypt(plainText);
        string cipher2 = _service.Encrypt(plainText);

        Assert.NotEqual(cipher1, cipher2);
    }

    // Edge Case
    [Fact]
    public void Decrypt_WithInvalidCipherText_ReturnsEmptyString()
    {
        string invalidCipher = "eyJhbGciOiJkaXIiLCJlbmMiOiJBMjU2R0NNLVNIQTI1NiJ9.."; // Invalid Base64 + incorrect length

        string result = _service.Decrypt(invalidCipher);

        Assert.Equal(string.Empty, result);
    }

    // Sad Path
    [Fact]
    public void Decrypt_WithTamperedCiphertext_ReturnsEmptyString()
    {
        // Generate a valid ciphertext
        string original = "my_secret_value";
        string validCipher = _service.Encrypt(original);

        // Tamper with the ciphertext (flip a bit in the encrypted data)
        char[] tampered = validCipher.ToCharArray();
        int tamperIndex = tampered.Length / 2;
        tampered[tamperIndex] = tampered[tamperIndex] == 'a' ? 'b' : 'a';
        string tamperedCipher = new string(tampered);

        // Decrypt the tampered ciphertext
        string result = _service.Decrypt(tamperedCipher);

        // Should return empty string as the tag validation will fail
        Assert.Equal(string.Empty, result); 
    }

    // Sad Path
    [Fact]
    public void Decrypt_WithEmptyString_ReturnsEmptyString()
    {
        string result = _service.Decrypt(string.Empty);

        Assert.Equal(string.Empty, result);
    }
}