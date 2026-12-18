using System.ComponentModel.DataAnnotations;

namespace SmartLunch.Models.ViewModels;

public class ParentCalendarViewModel
{
    public int? SelectedChildId { get; set; }
    public Child? SelectedChild { get; set; }
    public List<Child> Children { get; set; } = new();

    public int Month { get; set; }
    public int Year { get; set; }
    public string MonthName { get; set; } = string.Empty;

    public decimal ParentBalance { get; set; }
    public string? SelectedSchoolName { get; set; }
    public string? SelectedSchoolCity { get; set; }
    public List<string> ChildAllergies { get; set; } = new();
    public List<List<CalendarDayItemViewModel>> Weeks { get; set; } = new();
}

public class CalendarDayItemViewModel
{
    public DateOnly Date { get; set; }
    public int DailyMenuId { get; set; }
    public bool IsClosed { get; set; }
    public bool IsCutoffPassed { get; set; } // Après 08 h 30 le jour du repas ou date passée
    public bool CanCancelOrModify { get; set; }

    public Order? ExistingOrder { get; set; }
    public List<CalendarMealItemViewModel> Meals { get; set; } = new();
}

public class CalendarMealItemViewModel
{
    public int MealId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }

    public bool IsPopular { get; set; }
    public bool IsFavorite { get; set; }
    public bool HasAllergyConflict { get; set; }
    public List<string> ConflictingAllergies { get; set; } = new();
}

public class BatchOrderSubmissionModel
{
    public int ChildId { get; set; }
    public bool UseCredits { get; set; }
    public List<DayOrderSelection> Selections { get; set; } = new();
}

public class DayOrderSelection
{
    public int DailyMenuId { get; set; }
    public int MealId { get; set; }
    public bool HasExtraPortion { get; set; }
}

public class ParentOrdersViewModel
{
    public List<Child> Children { get; set; } = new();
    public int? SelectedChildId { get; set; }
    public List<ParentOrderItemViewModel> Orders { get; set; } = new();
}

public class ParentOrderItemViewModel
{
    public int Id { get; set; }
    public DateOnly OrderDate { get; set; }
    public string ChildFullName { get; set; } = string.Empty;
    public string ClassNumber { get; set; } = string.Empty;
    public string MealName { get; set; } = string.Empty;
    public bool HasExtraPortion { get; set; }
    public decimal TotalPrice { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool CanCancel { get; set; }
}

public class ParentCreditsViewModel
{
    public decimal Balance { get; set; }
    public string CardholderName { get; set; } = string.Empty;
    public string CardNumber { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public InteracTopUpViewModel InteracTopUp { get; set; } = new();
    public List<CreditTransaction> Transactions { get; set; } = new();
    public List<CreditTopUpOrder> PendingTopUpOrders { get; set; } = new();
    public AddCreditsInputModel TopUpInput { get; set; } = new();
    public bool EnableDevValidation { get; set; }
    public bool IsStripeConfigured { get; set; }
    public bool IsPayPalConfigured { get; set; }
}

public class InteracTopUpViewModel
{
    [Required(ErrorMessage = "Le montant est requis.")]
    [Range(1.00, 500.00, ErrorMessage = "Le montant doit être compris entre 1,00 $ et 500,00 $.")]
    [Display(Name = "Montant à transférer ($)")]
    public decimal Amount { get; set; } = 25.00m;

    [Required(ErrorMessage = "Le courriel Interac est requis.")]
    [EmailAddress(ErrorMessage = "Format de courriel invalide.")]
    [Display(Name = "Courriel de l'émetteur Interac")]
    public string InteracEmail { get; set; } = string.Empty;

    [StringLength(120, ErrorMessage = "Le message ne doit pas dépasser 120 caractères.")]
    [Display(Name = "Message (optionnel)")]
    public string? Note { get; set; }
}

public class AddCreditsInputModel
{
    public decimal Amount { get; set; } = 25.00m;
    public string PaymentProvider { get; set; } = "Stripe";
}

public class CreditCheckoutViewModel
{
    public CreditTopUpOrder Order { get; set; } = null!;
    public decimal CurrentBalance { get; set; }
    public decimal ProjectedBalance { get; set; }
    public bool EnableDevValidation { get; set; }
    public bool IsProviderConfigured { get; set; }
}
