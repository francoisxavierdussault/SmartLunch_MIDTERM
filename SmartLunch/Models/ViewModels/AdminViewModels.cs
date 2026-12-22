using System.ComponentModel.DataAnnotations;

namespace SmartLunch.Models.ViewModels;

public class AdminDailyReportViewModel
{
    public int SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public string SchoolCity { get; set; } = string.Empty;
    public bool IsSuperAdmin { get; set; }
    public List<SchoolLookupDto> QuickSchools { get; set; } = new();

    public DateOnly SelectedDate { get; set; }
    public List<Order> Orders { get; set; } = new();

    // Totaux pour la préparation en cuisine
    public Dictionary<string, int> MealCounts { get; set; } = new();
    public int TotalOrders { get; set; }
    public int TotalExtraPortions { get; set; }
}

public class AdminMenusIndexViewModel
{
    public int SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public string SchoolCity { get; set; } = string.Empty;
    public bool IsSuperAdmin { get; set; }
    public List<SchoolLookupDto> QuickSchools { get; set; } = new();

    public int Month { get; set; }
    public int Year { get; set; }
    public string MonthName { get; set; } = string.Empty;
    public List<DailyMenu> DailyMenus { get; set; } = new();
}

public class AdminPlanMenuViewModel
{
    public int SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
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
    public int SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public bool IsSuperAdmin { get; set; }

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
    public bool IsSuperAdmin { get; set; }
    public bool CanChangePasswords { get; set; }
    public int? FilterSchoolId { get; set; }
    public string? ScopeSchoolName { get; set; }
    public List<SchoolLookupDto> QuickSchools { get; set; } = new();
    public List<AdminUserItemViewModel> Users { get; set; } = new();
}

public class AdminUserItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public int? SchoolId { get; set; }
    public string? SchoolName { get; set; }
    public string? SchoolCity { get; set; }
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

    [Display(Name = "École primaire")]
    public int? SchoolId { get; set; }

    public string? SelectedSchoolName { get; set; }
    public string? SelectedSchoolDetails { get; set; }
    public bool IsSuperAdmin { get; set; }
    public List<string> AvailableCities { get; set; } = new();

    [Range(0, 5000, ErrorMessage = "Le solde initial doit être entre 0 $ et 5 000 $.")]
    [Display(Name = "Solde initial ($)")]
    public decimal InitialCredit { get; set; } = 0.00m;
}

public class AdminBalanceAdjustmentViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Range(0.01, 5000.00, ErrorMessage = "Le montant doit être compris entre 0,01 $ et 5 000,00 $.")]
    public decimal Amount { get; set; }

    [StringLength(120)]
    public string? Reason { get; set; }
}

public class AdminSetBalanceViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Range(0.00, 5000.00, ErrorMessage = "Le solde doit être compris entre 0,00 $ et 5 000,00 $.")]
    public decimal NewBalance { get; set; }

    [StringLength(120)]
    public string? Reason { get; set; }
}

public class AdminChangePasswordViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le nouveau mot de passe est requis.")]
    [StringLength(100, ErrorMessage = "Le mot de passe doit comporter entre {2} et {1} caractères.", MinimumLength = 4)]
    [DataType(DataType.Password)]
    [Display(Name = "Nouveau mot de passe")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "La confirmation du mot de passe est requise.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Les deux mots de passe ne correspondent pas.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmer le mot de passe")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
