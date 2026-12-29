using E_Recharge.Models;

namespace E_Recharge.Models.DTOs;

/// <summary>Data returned after a successful login: JWT access token, expiry and basic user info.</summary>
public class LoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAt { get; set; }

    /// <summary>Lower-case role name placed in the token ("agent" or "admin").</summary>
    public string Role { get; set; } = string.Empty;

    public UserResponse User { get; set; } = new();

    public static LoginResponse From(User user, string role, string accessToken, DateTime expiresAt) => new()
    {
        AccessToken = accessToken,
        TokenType = "Bearer",
        ExpiresAt = expiresAt,
        Role = role,
        User = UserResponse.From(user)
    };
}
