namespace SmartLunch.Models;

public class Child
{
    public int Id { get; set; }

    public string ParentId { get; set; } = string.Empty;
    public ApplicationUser Parent { get; set; } = null!;

    public int? SchoolId { get; set; }
    public School? School { get; set; }

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string ClassNumber { get; set; } = string.Empty;
    public string FoodPreferences { get; set; } = string.Empty;

    public ICollection<ChildAllergy> ChildAllergies { get; set; } = new List<ChildAllergy>();
    public ICollection<FavoriteMeal> FavoriteMeals { get; set; } = new List<FavoriteMeal>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
