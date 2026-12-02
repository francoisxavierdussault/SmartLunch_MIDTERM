using System.ComponentModel.DataAnnotations;

namespace SmartLunch.Models.ViewModels;

public class AdminDailyReportViewModel
{
    public DateOnly SelectedDate { get; set; }
    public List<Order> Orders { get; set; } = new();

    // Totaux pour la préparation en cuisine
    public Dictionary<string, int> MealCounts { get; set; } = new();
    public int TotalOrders { get; set; }
    public int TotalExtraPortions { get; set; }
}

public class AdminMenusIndexViewModel
{
    public int Month { get; set; }
    public int Year { get; set; }
    public string MonthName { get; set; } = string.Empty;
    public List<DailyMenu> DailyMenus { get; set; } = new();
}

public class AdminPlanMenuViewModel
{
    public int? DailyMenuId { get; set; }

    [Required]
    public DateOnly MenuDate { get; set; }

    [Display(Name = "Journée fermée / pédagogique")]
    public bool IsClosed { get; set; }

    [Display(Name = "Repas 1")]
    public int Meal1Id { get; set; }

    [Display(Name = "Repas 2")]
    public int Meal2Id { get; set; }

    [Display(Name = "Repas 3")]
    public int Meal3Id { get; set; }

    public List<Meal> AvailableMeals { get; set; } = new();
}

public class EmergencyCancelViewModel
{
    [Required]
    public DateOnly Date { get; set; }

    public int AffectedOrdersCount { get; set; }
    public decimal TotalRefundAmount { get; set; }
    public bool IsAlreadyClosed { get; set; }

    [Display(Name = "Motif de fermeture")]
    public string Reason { get; set; } = "Tempête de neige / Fermeture exceptionnelle";
}

public class AdminUsersIndexViewModel
{
    public string CurrentUserId { get; set; } = string.Empty;
    public List<AdminUserItemViewModel> Users { get; set; } = new();
}

public class AdminUserItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public decimal CreditBalance { get; set; }
    public int ChildrenCount { get; set; }
}

public class AdminCreateUserViewModel
{
    [Required(ErrorMessage = "Le nom complet est requis.")]
    [Display(Name = "Nom complet")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le courriel est requis.")]
    [EmailAddress(ErrorMessage = "Format de courriel invalide.")]
    [Display(Name = "Courriel")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le mot de passe est requis.")]
    [StringLength(100, ErrorMessage = "Le mot de passe doit comporter au moins {2} caractères.", MinimumLength = 4)]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Rôle")]
    public string Role { get; set; } = "Parent";

    [Range(0, 1000, ErrorMessage = "Le solde initial doit être entre 0 $ et 1000 $.")]
    [Display(Name = "Crédit initial ($)")]
    public decimal InitialCredit { get; set; } = 0.00m;
}
