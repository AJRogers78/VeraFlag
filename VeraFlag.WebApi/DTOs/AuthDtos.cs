namespace VeraFlag.WebApi.DTOs;

public class LoginRequest
{
    public required string EmailOrUsername { get; set; }
    public required string Password { get; set; }
}

public class AuthResponse
{
    public required string AccessToken { get; set; }
    public required string TokenType { get; set; } = "bearer";
    public int ExpiresIn { get; set; } // Seconds until expiry
    public required UserResponse User { get; set; }
}

public class RefreshTokenRequest
{
    public string? RefreshToken { get; set; } // Optional if passed via HttpOnly cookie
}
