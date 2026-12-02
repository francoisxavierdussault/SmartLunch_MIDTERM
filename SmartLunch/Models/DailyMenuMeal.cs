namespace SmartLunch.Models;

public class DailyMenuMeal
{
    public int DailyMenuId { get; set; }
    public DailyMenu DailyMenu { get; set; } = null!;

    public int MealId { get; set; }
    public Meal Meal { get; set; } = null!;
}
