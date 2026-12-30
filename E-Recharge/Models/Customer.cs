using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace E_Recharge.Models;

/// <summary>Customer data stored in the SQL Server Customers table.</summary>
public class Customer
{
    [Key]
    public int Id { get; set; }

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mobile number is required.")]
    [StringLength(15)]
    public string MobileNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Address is required.")]
    [StringLength(300)]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Meter number is required.")]
    [StringLength(50)]
    public string MeterNumber { get; set; } = string.Empty;

    /// <summary>Agent (Users.Id where RoleId = 2) that owns this customer.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "AgentId is required.")]
    public int AgentId { get; set; }

    [ForeignKey(nameof(AgentId))]
    [JsonIgnore]                      // used only for EF joins (e.g. Bills -> Customer -> Agent)
    public User? Agent { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
