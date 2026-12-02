namespace SmartLunch.Models;

public class FavoriteMeal
{
    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public int MealId { get; set; }
    public Meal Meal { get; set; } = null!;
}
