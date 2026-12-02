namespace SmartLunch.Models;

public class DailyMenu
{
    public int Id { get; set; }

    public int SchoolId { get; set; }
    public School School { get; set; } = null!;

    public DateOnly MenuDate { get; set; }
    public bool IsClosed { get; set; }

    public ICollection<DailyMenuMeal> DailyMenuMeals { get; set; } = new List<DailyMenuMeal>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
