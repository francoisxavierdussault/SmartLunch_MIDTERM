using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;

namespace SmartLunch.Services;

public interface IMealService
{
    Task<List<Meal>> GetAllAsync();
    Task<Meal?> GetByIdAsync(int id);
    Task CreateAsync(Meal meal);
    Task<bool> UpdateAsync(Meal meal);
    Task<(bool Success, string Message)> DeleteAsync(int id);
    Task<Meal?> TogglePopularAsync(int id);
}

public class MealService : IMealService
{
    private readonly ApplicationDbContext _context;

    public MealService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Meal>> GetAllAsync()
    {
        return await _context.Meals
            .AsNoTracking()
            .OrderBy(m => m.Name)
            .ToListAsync();
    }

    public async Task<Meal?> GetByIdAsync(int id)
    {
        return await _context.Meals
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id);
    }

    public async Task CreateAsync(Meal meal)
    {
        _context.Meals.Add(meal);
        await _context.SaveChangesAsync();
    }

    public async Task<bool> UpdateAsync(Meal meal)
    {
        var existing = await _context.Meals.FindAsync(meal.Id);
        if (existing == null) return false;

        existing.Name = meal.Name.Trim();
        existing.Description = meal.Description?.Trim() ?? string.Empty;
        existing.Price = meal.Price;
        existing.IngredientsAndAllergens = meal.IngredientsAndAllergens?.Trim() ?? string.Empty;
        existing.IsPopular = meal.IsPopular;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<(bool Success, string Message)> DeleteAsync(int id)
    {
        var meal = await _context.Meals
            .Include(m => m.Orders)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (meal == null)
        {
            return (false, "Repas introuvable.");
        }

        if (meal.Orders.Any(o => o.Status == "Active"))
        {
            return (false, "Impossible de supprimer ce repas car des commandes actives y sont associées.");
        }

        _context.Meals.Remove(meal);
        await _context.SaveChangesAsync();
        return (true, $"Le repas '{meal.Name}' a été supprimé.");
    }

    public async Task<Meal?> TogglePopularAsync(int id)
    {
        var meal = await _context.Meals.FindAsync(id);
        if (meal == null) return null;

        meal.IsPopular = !meal.IsPopular;
        await _context.SaveChangesAsync();
        return meal;
    }
}
