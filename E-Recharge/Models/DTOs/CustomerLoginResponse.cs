using E_Recharge.Models;

namespace E_Recharge.Models.DTOs;

/// <summary>Data returned after a successful customer login.</summary>
public class CustomerLoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAt { get; set; }
    public string Role { get; set; } = "customer";
    public CustomerResponse Customer { get; set; } = new();

    public static CustomerLoginResponse From(Customer customer, string accessToken, DateTime expiresAt) => new()
    {
        AccessToken = accessToken,
        TokenType = "Bearer",
        ExpiresAt = expiresAt,
        Role = "customer",
        Customer = CustomerResponse.From(customer)
    };
}
