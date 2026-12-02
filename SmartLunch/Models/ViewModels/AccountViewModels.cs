using System.ComponentModel.DataAnnotations;

namespace SmartLunch.Models.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Le courriel est requis.")]
    [EmailAddress(ErrorMessage = "Format de courriel invalide.")]
    [Display(Name = "Courriel")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le mot de passe est requis.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Se souvenir de moi")]
    public bool RememberMe { get; set; }
}

public class RegisterViewModel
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

    [DataType(DataType.Password)]
    [Display(Name = "Confirmer le mot de passe")]
    [Compare("Password", ErrorMessage = "Les deux mots de passe ne correspondent pas.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Display(Name = "Type de compte")]
    public string Role { get; set; } = "Parent";

    [Required(ErrorMessage = "Veuillez sélectionner votre école primaire.")]
    [Range(1, int.MaxValue, ErrorMessage = "Veuillez sélectionner une école primaire valide.")]
    [Display(Name = "École primaire")]
    public int? SchoolId { get; set; }

    public string? SelectedSchoolName { get; set; }
    public string? SelectedSchoolDetails { get; set; }
    public List<string> AvailableCities { get; set; } = new();
}

public class RegisterConfirmationViewModel
{
    public string Email { get; set; } = string.Empty;
    public bool IsResendConfigured { get; set; }
    public bool UsedDevFallback { get; set; }
    public string? DevVerificationUrl { get; set; }
    public string? DeliveryError { get; set; }
}

public class ResendEmailConfirmationViewModel
{
    [Required(ErrorMessage = "Le courriel est requis.")]
    [EmailAddress(ErrorMessage = "Format de courriel invalide.")]
    [Display(Name = "Courriel")]
    public string Email { get; set; } = string.Empty;
}
