namespace SmartLunch.Models;

public class CreditTransaction
{
    public int Id { get; set; }

    public string ParentId { get; set; } = string.Empty;
    public ApplicationUser Parent { get; set; } = null!;

    public int? OrderId { get; set; }
    public Order? Order { get; set; }

    public decimal Amount { get; set; }

    // "Added" ou "Used"
    public string Type { get; set; } = "Added";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Description { get; set; } = string.Empty;
}
