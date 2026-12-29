using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace E_Recharge.Models;

/// <summary>Lookup table: 1 = Admin, 2 = Agent (seeded in AppDbContext).</summary>
public class Role
{
    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(20)]
    public string Name { get; set; } = string.Empty;

    [JsonIgnore]                      // avoids circular JSON (Role.Users -> User.Role...)
    public ICollection<User> Users { get; set; } = new List<User>();
}
