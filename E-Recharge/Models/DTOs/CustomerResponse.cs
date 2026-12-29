namespace E_Recharge.Models.DTOs;

/// <summary>Customer data returned by the API.</summary>
public class CustomerResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string MeterNumber { get; set; } = string.Empty;
    public int AgentId { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }

    public static CustomerResponse From(Customer customer) => new()
    {
        Id = customer.Id,
        Name = customer.Name,
        MobileNumber = customer.MobileNumber,
        Address = customer.Address,
        MeterNumber = customer.MeterNumber,
        AgentId = customer.AgentId,
        IsActive = customer.IsActive,
        CreatedAt = customer.CreatedAt
    };
}
