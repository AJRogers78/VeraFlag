using VeraFlag.Domain.Entities;

namespace VeraFlag.Infrastructure.Interfaces;

public interface IAuthService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string password);
    (string Token, int ExpiresIn) GenerateJwtToken(User user);
    string GenerateRefreshToken();
}
