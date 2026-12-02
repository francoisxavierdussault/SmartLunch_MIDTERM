using System.ComponentModel.DataAnnotations;

namespace SmartLunch.Models.ViewModels;

public class AllergyCheckBoxItem
{
    public int AllergyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
}

public class ChildFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [Display(Name = "Prénom")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le nom de famille est obligatoire.")]
    [Display(Name = "Nom de famille")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le numéro de classe est obligatoire (ex: E-31).")]
    [Display(Name = "Numéro de classe")]
    public string ClassNumber { get; set; } = string.Empty;

    [Display(Name = "Préférences alimentaires (ex: sans ketchup, sans fromage)")]
    public string? FoodPreferences { get; set; }

    public int? SchoolId { get; set; }
    public string? SchoolName { get; set; }

    public List<AllergyCheckBoxItem> AvailableAllergies { get; set; } = new();
}
