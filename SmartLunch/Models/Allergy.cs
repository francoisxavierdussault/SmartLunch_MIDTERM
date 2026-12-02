namespace SmartLunch.Models;

public class Allergy
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<ChildAllergy> ChildAllergies { get; set; } = new List<ChildAllergy>();
}
