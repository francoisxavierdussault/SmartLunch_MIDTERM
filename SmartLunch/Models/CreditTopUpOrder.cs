namespace SmartLunch.Models;

public class CreditTopUpOrder
{
    public int Id { get; set; }

    public string ParentId { get; set; } = string.Empty;
    public ApplicationUser Parent { get; set; } = null!;

    public string ReferenceCode { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    // "Stripe" ou "PayPal"
    public string PaymentProvider { get; set; } = "Stripe";

    // "Pending", "Completed" ou "Cancelled"
    public string Status { get; set; } = "Pending";

    public bool IsDevValidated { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}
