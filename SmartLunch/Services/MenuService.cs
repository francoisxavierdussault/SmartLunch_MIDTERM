using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;

namespace SmartLunch.Services;

public interface IMenuService
{
    Task<AdminMenusIndexViewModel> GetMonthMenusAsync(int schoolId, int month, int year);
    Task<AdminPlanMenuViewModel> BuildPlanFormAsync(int schoolId, DateOnly date);
    Task<(bool Success, string? Error)> SavePlanAsync(int schoolId, AdminPlanMenuViewModel model);
    Task<(bool Success, string Message)> GenerateMonthAsync(int schoolId, int month, int year);
}

public class MenuService : IMenuService
{
    private readonly ApplicationDbContext _context;

    public MenuService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AdminMenusIndexViewModel> GetMonthMenusAsync(int schoolId, int month, int year)
    {
        var school = await _context.Schools
            .AsNoTracking()
            .Where(s => s.Id == schoolId)
            .Select(s => new { s.Name, s.City })
            .FirstOrDefaultAsync();

        var dailyMenus = await _context.DailyMenus
            .AsNoTracking()
            .Where(dm => dm.SchoolId == schoolId && dm.MenuDate.Year == year && dm.MenuDate.Month == month)
            .Include(dm => dm.DailyMenuMeals)
                .ThenInclude(dmm => dmm.Meal)
            .OrderBy(dm => dm.MenuDate)
            .ToListAsync();

        var culture = new CultureInfo("fr-CA");
        return new AdminMenusIndexViewModel
        {
            SchoolId = schoolId,
            SchoolName = school?.Name ?? "École",
            SchoolCity = school?.City ?? string.Empty,
            Month = month,
            Year = year,
            MonthName = culture.DateTimeFormat.GetMonthName(month),
            DailyMenus = dailyMenus
        };
    }

    public async Task<AdminPlanMenuViewModel> BuildPlanFormAsync(int schoolId, DateOnly date)
    {
        var schoolName = await _context.Schools
            .AsNoTracking()
            .Where(s => s.Id == schoolId)
            .Select(s => s.Name)
            .FirstOrDefaultAsync() ?? "École";

        var existingMenu = await _context.DailyMenus
            .AsNoTracking()
            .Include(dm => dm.DailyMenuMeals)
            .FirstOrDefaultAsync(dm => dm.SchoolId == schoolId && dm.MenuDate == date);

        var availableMeals = await _context.Meals
            .AsNoTracking()
            .OrderBy(m => m.Name)
            .ToListAsync();

        var mealIds = existingMenu?.DailyMenuMeals.Select(dmm => dmm.MealId).ToList() ?? new List<int>();

        return new AdminPlanMenuViewModel
        {
            SchoolId = schoolId,
            SchoolName = schoolName,
            DailyMenuId = existingMenu?.Id,
            MenuDate = date,
            IsClosed = existingMenu?.IsClosed ?? false,
            Meal1Id = mealIds.Count > 0 ? mealIds[0] : (availableMeals.Count > 0 ? availableMeals[0].Id : 0),
            Meal2Id = mealIds.Count > 1 ? mealIds[1] : (availableMeals.Count > 1 ? availableMeals[1].Id : 0),
            Meal3Id = mealIds.Count > 2 ? mealIds[2] : (availableMeals.Count > 2 ? availableMeals[2].Id : 0),
            AvailableMeals = availableMeals
        };
    }

    public async Task<(bool Success, string? Error)> SavePlanAsync(int schoolId, AdminPlanMenuViewModel model)
    {
        model.SchoolId = schoolId;
        model.SchoolName = await _context.Schools
            .AsNoTracking()
            .Where(s => s.Id == schoolId)
            .Select(s => s.Name)
            .FirstOrDefaultAsync() ?? "École";

        model.AvailableMeals = await _context.Meals
            .AsNoTracking()
            .OrderBy(m => m.Name)
            .ToListAsync();

        if (!model.IsClosed)
        {
            // Exactement 3 repas distincts par journée ouverte
            if (model.Meal1Id <= 0 || model.Meal2Id <= 0 || model.Meal3Id <= 0)
            {
                return (false, "Vous devez sélectionner exactement trois choix de repas pour une journée ouverte.");
            }

            var selectedIds = new HashSet<int> { model.Meal1Id, model.Meal2Id, model.Meal3Id };
            if (selectedIds.Count < 3)
            {
                return (false, "Les trois choix de repas doivent être différents.");
            }
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var dailyMenu = await _context.DailyMenus
            .Include(dm => dm.DailyMenuMeals)
            .FirstOrDefaultAsync(dm => dm.SchoolId == schoolId && dm.MenuDate == model.MenuDate);

        if (dailyMenu == null)
        {
            dailyMenu = new DailyMenu
            {
                SchoolId = schoolId,
                MenuDate = model.MenuDate,
                IsClosed = model.IsClosed
            };
            _context.DailyMenus.Add(dailyMenu);
            await _context.SaveChangesAsync();
        }
        else
        {
            dailyMenu.IsClosed = model.IsClosed;
            _context.DailyMenuMeals.RemoveRange(dailyMenu.DailyMenuMeals);
            await _context.SaveChangesAsync();
        }

        if (!model.IsClosed)
        {
            _context.DailyMenuMeals.AddRange(
                new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = model.Meal1Id },
                new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = model.Meal2Id },
                new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = model.Meal3Id }
            );
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        return (true, null);
    }

    public async Task<(bool Success, string Message)> GenerateMonthAsync(int schoolId, int month, int year)
    {
        var allMeals = await _context.Meals.AsNoTracking().ToListAsync();
        if (allMeals.Count < 3)
        {
            return (false, "Ajoutez au moins 3 repas au catalogue avant de générer le mois.");
        }

        int daysInMonth = DateTime.DaysInMonth(year, month);
        var existingDates = await _context.DailyMenus
            .AsNoTracking()
            .Where(dm => dm.SchoolId == schoolId && dm.MenuDate.Year == year && dm.MenuDate.Month == month)
            .Select(dm => dm.MenuDate)
            .ToHashSetAsync();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var rng = new Random(year * 100 + month + schoolId * 31);
        int createdCount = 0;

        for (int day = 1; day <= daysInMonth; day++)
        {
            var menuDate = new DateOnly(year, month, day);
            if (menuDate.DayOfWeek == DayOfWeek.Saturday || menuDate.DayOfWeek == DayOfWeek.Sunday || existingDates.Contains(menuDate))
            {
                continue;
            }

            var dailyMenu = new DailyMenu
            {
                SchoolId = schoolId,
                MenuDate = menuDate,
                IsClosed = false
            };
            _context.DailyMenus.Add(dailyMenu);
            await _context.SaveChangesAsync();

            var picked = allMeals.OrderBy(_ => rng.Next()).Take(3).ToList();
            _context.DailyMenuMeals.AddRange(
                new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = picked[0].Id },
                new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = picked[1].Id },
                new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = picked[2].Id }
            );
            createdCount++;
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, createdCount > 0
            ? $"{createdCount} journée(s) scolaire(s) planifiée(s) automatiquement pour cette école."
            : "Toutes les journées de ce mois sont déjà planifiées pour cette école.");
    }
}
