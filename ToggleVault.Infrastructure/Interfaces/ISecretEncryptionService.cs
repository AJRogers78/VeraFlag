namespace ToggleVault.Infrastructure.Interfaces;

public interface ISecretEncryptionService
{
    /// <summary>
    /// Encrypts a plain text value into a base64 string combining IV, Ciphertext
    /// and Auth Tag.
    /// </summary>
    string Encrypt(string plainText);

    /// <summary>
    /// Decrypts a base64 string (IV + Ciphertext + Auth Tag) into a plain text string.
    /// </summary>
    string Decrypt(string cipherText);
}