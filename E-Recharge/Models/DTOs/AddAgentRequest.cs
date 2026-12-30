using System.ComponentModel.DataAnnotations;

namespace E_Recharge.Models.DTOs;

/// <summary>
/// Request body for POST api/User/AddAgent (Admin only).
/// RoleId is not accepted: the service always creates the user with the Agent role.
/// </summary>
public class AddAgentRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters.")]
    public string Password { get; set; } = string.Empty;
}
