using System.ComponentModel.DataAnnotations;

namespace SmartLunch.Models.ViewModels;

public class SchoolLookupDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SchoolBoard { get; set; } = string.Empty;
    public string Sector { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
}

public class SchoolDirectoryViewModel
{
    public string? Search { get; set; }
    public string? SelectedCity { get; set; }
    public string? SelectedBoard { get; set; }
    public string? SelectedSector { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }
    public int TotalActiveCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));

    public List<string> Cities { get; set; } = new();
    public List<string> SchoolBoards { get; set; } = new();
    public List<SchoolListItemViewModel> Schools { get; set; } = new();
}

public class SchoolListItemViewModel
{
    public int Id { get; set; }
    public string MeqCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SchoolBoard { get; set; } = string.Empty;
    public string Sector { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int AdminsCount { get; set; }
    public int ParentsCount { get; set; }
    public int ChildrenCount { get; set; }
    public int PlannedMenusCount { get; set; }
}

public class SchoolFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom de l'école est obligatoire.")]
    [StringLength(160)]
    [Display(Name = "Nom de l'école primaire")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Centre de services scolaire / Commission scolaire")]
    [StringLength(160)]
    public string SchoolBoard { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Secteur")]
    public string Sector { get; set; } = "Public";

    [Required(ErrorMessage = "La ville ou l'arrondissement est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Ville / Municipalité")]
    public string City { get; set; } = "Montréal";

    [StringLength(200)]
    [Display(Name = "Adresse")]
    public string? Address { get; set; }

    [StringLength(16)]
    [Display(Name = "Code postal")]
    public string? PostalCode { get; set; }

    [StringLength(32)]
    [Display(Name = "Code MEQ (optionnel)")]
    public string? MeqCode { get; set; }

    [Display(Name = "École active (visible lors de l'inscription)")]
    public bool IsActive { get; set; } = true;
}
