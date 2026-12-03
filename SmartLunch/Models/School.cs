namespace SmartLunch.Models;

public class School
{
    public int Id { get; set; }

    public string MeqCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SchoolBoard { get; set; } = string.Empty;

    // "Public" ou "Privé"
    public string Sector { get; set; } = "Public";

    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ApplicationUser> Users { get; set; } = new List<ApplicationUser>();
    public ICollection<Child> Children { get; set; } = new List<Child>();
    public ICollection<DailyMenu> DailyMenus { get; set; } = new List<DailyMenu>();
}
