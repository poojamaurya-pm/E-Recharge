using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace E_Recharge.Models;

/// <summary>Login account for an Admin or an Agent (stored in dbo.Users).</summary>
public class User
{
    [Key]
    public int Id { get; set; }

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(400)]
    [JsonIgnore]                      // never send the hash back to API clients
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Foreign key to Roles: 1 = Admin, 2 = Agent.</summary>
    [Required]
    public int RoleId { get; set; }

    [ForeignKey(nameof(RoleId))]
    [JsonIgnore]                      // avoids circular JSON (User.Role.Users...)
    public Role? Role { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
