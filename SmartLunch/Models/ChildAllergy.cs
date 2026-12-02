namespace SmartLunch.Models;

public class ChildAllergy
{
    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public int AllergyId { get; set; }
    public Allergy Allergy { get; set; } = null!;
}
