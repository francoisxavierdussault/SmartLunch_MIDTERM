using Microsoft.AspNetCore.Identity;

namespace SmartLunch.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public decimal CreditBalance { get; set; } = 0.00m;

    public int? SchoolId { get; set; }
    public School? School { get; set; }

    public ICollection<Child> Children { get; set; } = new List<Child>();
    public ICollection<CreditTransaction> CreditTransactions { get; set; } = new List<CreditTransaction>();
    public ICollection<CreditTopUpOrder> CreditTopUpOrders { get; set; } = new List<CreditTopUpOrder>();
}
