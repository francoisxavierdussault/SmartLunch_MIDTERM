using System.ComponentModel.DataAnnotations;

namespace SmartLunch.Models;

public class Meal
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom du repas est obligatoire.")]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(300)]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, 100.00, ErrorMessage = "Le prix doit être compris entre 0,01 $ et 100,00 $.")]
    public decimal Price { get; set; }

    [StringLength(300)]
    public string IngredientsAndAllergens { get; set; } = string.Empty;

    public bool IsPopular { get; set; }

    public ICollection<DailyMenuMeal> DailyMenuMeals { get; set; } = new List<DailyMenuMeal>();
    public ICollection<FavoriteMeal> FavoriteMeals { get; set; } = new List<FavoriteMeal>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
