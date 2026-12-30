using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using E_Recharge.Models;
using Microsoft.IdentityModel.Tokens;

namespace E_Recharge.Helpers;

/// <summary>Creates signed JWT access tokens (HMAC-SHA256).</summary>
public static class JwtTokenHelper
{
    public static (string Token, DateTime ExpiresAt) GenerateAccessToken(
        User user, string role, JwtSettings settings)
    {
        // Standard short JWT claim names: sub, email, jti, unique_name, role.
        // On validation, sub -> ClaimTypes.NameIdentifier and role -> ClaimTypes.Role.
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.Name),
            new("role", role)
        };

        return CreateToken(claims, settings);
    }

    /// <summary>Creates a JWT for a logged-in customer (role "customer").</summary>
    public static (string Token, DateTime ExpiresAt) GenerateCustomerAccessToken(
        Customer customer, JwtSettings settings)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, customer.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.UniqueName, customer.Name),
            new("role", "customer"),
            new("mobile_number", customer.MobileNumber),
            new("meter_number", customer.MeterNumber)
        };

        return CreateToken(claims, settings);
    }

    private static (string Token, DateTime ExpiresAt) CreateToken(
        List<Claim> claims, JwtSettings settings)
    {
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        DateTime expiresAt = DateTime.UtcNow.AddMinutes(settings.ExpiryMinutes);

        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
