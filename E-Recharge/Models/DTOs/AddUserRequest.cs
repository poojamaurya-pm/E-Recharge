using System.ComponentModel.DataAnnotations;
using E_Recharge.Helpers;

namespace E_Recharge.Models.DTOs;

/// <summary>Request body for POST api/User/AddUser. Accepts a plain password; the service stores only its hash.</summary>
public class AddUserRequest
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

    /// <summary>1 = Admin, 2 = Agent.</summary>
    [Range(AppConstants.AdminRoleId, AppConstants.AgentRoleId,
        ErrorMessage = "RoleId must be 1 (Admin) or 2 (Agent).")]
    public int RoleId { get; set; }
}
