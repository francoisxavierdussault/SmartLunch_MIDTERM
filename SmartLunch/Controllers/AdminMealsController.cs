using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Administrator,SuperAdmin")]
public class AdminMealsController : Controller
{
    private readonly IMealService _mealService;

    public AdminMealsController(IMealService mealService)
    {
        _mealService = mealService;
    }

    public async Task<IActionResult> Index()
    {
        var meals = await _mealService.GetAllAsync();
        return View(meals);
    }

    public IActionResult Create()
    {
        return View(new Meal());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Description,Price,IngredientsAndAllergens,IsPopular")] Meal meal)
    {
        if (!ModelState.IsValid)
        {
            return View(meal);
        }

        await _mealService.CreateAsync(meal);
        TempData["Success"] = $"Le repas '{meal.Name}' a été ajouté avec succès.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var meal = await _mealService.GetByIdAsync(id);
        if (meal == null) return NotFound();

        return View(meal);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,Price,IngredientsAndAllergens,IsPopular")] Meal meal)
    {
        if (id != meal.Id) return BadRequest();
        if (!ModelState.IsValid) return View(meal);

        if (!await _mealService.UpdateAsync(meal)) return NotFound();

        TempData["Success"] = $"Le repas '{meal.Name}' a été modifié avec succès.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var (success, message) = await _mealService.DeleteAsync(id);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePopular(int id)
    {
        var meal = await _mealService.TogglePopularAsync(id);
        if (meal == null) return NotFound();

        TempData["Success"] = meal.IsPopular
            ? $"'{meal.Name}' est maintenant marqué comme repas populaire."
            : $"'{meal.Name}' n'est plus marqué comme populaire.";

        return RedirectToAction(nameof(Index));
    }
}
