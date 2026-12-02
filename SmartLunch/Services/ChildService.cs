using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;

namespace SmartLunch.Services;

public interface IChildService
{
    Task<List<Child>> GetChildrenByParentAsync(string parentId);
    Task<ChildFormViewModel> BuildCreateFormAsync();
    Task<ChildFormViewModel?> BuildEditFormAsync(int childId, string parentId);
    Task<Child> CreateChildAsync(string parentId, ChildFormViewModel model);
    Task<Child?> UpdateChildAsync(int childId, string parentId, ChildFormViewModel model);
    Task<Child?> DeleteChildAsync(int childId, string parentId);
}

public class ChildService : IChildService
{
    private readonly ApplicationDbContext _context;

    public ChildService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Child>> GetChildrenByParentAsync(string parentId)
    {
        return await _context.Children
            .AsNoTracking()
            .Where(c => c.ParentId == parentId)
            .Include(c => c.School)
            .Include(c => c.ChildAllergies)
                .ThenInclude(ca => ca.Allergy)
            .OrderBy(c => c.FirstName)
            .ToListAsync();
    }

    public async Task<ChildFormViewModel> BuildCreateFormAsync()
    {
        var allergies = await _context.Allergies
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .ToListAsync();

        return new ChildFormViewModel
        {
            AvailableAllergies = allergies.Select(a => new AllergyCheckBoxItem
            {
                AllergyId = a.Id,
                Name = a.Name,
                IsSelected = false
            }).ToList()
        };
    }

    public async Task<ChildFormViewModel?> BuildEditFormAsync(int childId, string parentId)
    {
        var child = await _context.Children
            .AsNoTracking()
            .Include(c => c.School)
            .Include(c => c.ChildAllergies)
            .FirstOrDefaultAsync(c => c.Id == childId && c.ParentId == parentId);

        if (child == null) return null;

        var allAllergies = await _context.Allergies
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .ToListAsync();

        var selectedIds = child.ChildAllergies.Select(ca => ca.AllergyId).ToHashSet();

        return new ChildFormViewModel
        {
            Id = child.Id,
            FirstName = child.FirstName,
            LastName = child.LastName,
            ClassNumber = child.ClassNumber,
            FoodPreferences = child.FoodPreferences,
            SchoolId = child.SchoolId,
            SchoolName = child.School?.Name,
            AvailableAllergies = allAllergies.Select(a => new AllergyCheckBoxItem
            {
                AllergyId = a.Id,
                Name = a.Name,
                IsSelected = selectedIds.Contains(a.Id)
            }).ToList()
        };
    }

    public async Task<Child> CreateChildAsync(string parentId, ChildFormViewModel model)
    {
        var parentSchoolId = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == parentId)
            .Select(u => u.SchoolId)
            .FirstOrDefaultAsync();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var child = new Child
        {
            ParentId = parentId,
            SchoolId = model.SchoolId ?? parentSchoolId,
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim(),
            ClassNumber = model.ClassNumber.Trim().ToUpper(),
            FoodPreferences = model.FoodPreferences?.Trim() ?? string.Empty
        };

        _context.Children.Add(child);
        await _context.SaveChangesAsync();

        var selectedAllergies = model.AvailableAllergies?.Where(a => a.IsSelected).ToList();
        if (selectedAllergies != null && selectedAllergies.Any())
        {
            foreach (var item in selectedAllergies)
            {
                _context.ChildAllergies.Add(new ChildAllergy
                {
                    ChildId = child.Id,
                    AllergyId = item.AllergyId
                });
            }
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        return child;
    }

    public async Task<Child?> UpdateChildAsync(int childId, string parentId, ChildFormViewModel model)
    {
        var child = await _context.Children
            .Include(c => c.ChildAllergies)
            .FirstOrDefaultAsync(c => c.Id == childId && c.ParentId == parentId);

        if (child == null) return null;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        child.FirstName = model.FirstName.Trim();
        child.LastName = model.LastName.Trim();
        child.ClassNumber = model.ClassNumber.Trim().ToUpper();
        child.FoodPreferences = model.FoodPreferences?.Trim() ?? string.Empty;

        _context.ChildAllergies.RemoveRange(child.ChildAllergies);

        if (model.AvailableAllergies != null)
        {
            foreach (var item in model.AvailableAllergies.Where(a => a.IsSelected))
            {
                _context.ChildAllergies.Add(new ChildAllergy
                {
                    ChildId = child.Id,
                    AllergyId = item.AllergyId
                });
            }
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return child;
    }

    public async Task<Child?> DeleteChildAsync(int childId, string parentId)
    {
        var child = await _context.Children
            .Include(c => c.Orders)
            .FirstOrDefaultAsync(c => c.Id == childId && c.ParentId == parentId);

        if (child == null) return null;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Supprime les commandes liées avant l'enfant (DeleteBehavior.Restrict)
        if (child.Orders.Any())
        {
            _context.Orders.RemoveRange(child.Orders);
        }

        _context.Children.Remove(child);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return child;
    }
}
