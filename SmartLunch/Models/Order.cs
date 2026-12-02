namespace SmartLunch.Models;

public class Order
{
    public int Id { get; set; }

    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public int MealId { get; set; }
    public Meal Meal { get; set; } = null!;

    public int DailyMenuId { get; set; }
    public DailyMenu DailyMenu { get; set; } = null!;

    public DateOnly OrderDate { get; set; }
    public bool HasExtraPortion { get; set; }
    public decimal TotalPrice { get; set; }

    // "Active" ou "Cancelled"
    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAt { get; set; }

    public ICollection<CreditTransaction> CreditTransactions { get; set; } = new List<CreditTransaction>();
}
