using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Administrator")]
public class AdminMenusController : Controller
{
    private readonly IMenuService _menuService;

    public AdminMenusController(IMenuService menuService)
    {
        _menuService = menuService;
    }

    public async Task<IActionResult> Index(int? month, int? year)
    {
        var today = DateTime.Today;
        var viewModel = await _menuService.GetMonthMenusAsync(month ?? today.Month, year ?? today.Year);
        return View(viewModel);
    }

    public async Task<IActionResult> Plan(DateOnly? date)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var model = await _menuService.BuildPlanFormAsync(targetDate);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Plan(AdminPlanMenuViewModel model)
    {
        var (success, error) = await _menuService.SavePlanAsync(model);
        if (!success)
        {
            if (!string.IsNullOrEmpty(error))
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return View(model);
        }

        TempData["Success"] = $"Le menu pour le {model.MenuDate:dd/MM/yyyy} a été enregistré avec succès.";
        return RedirectToAction(nameof(Index), new { month = model.MenuDate.Month, year = model.MenuDate.Year });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateMonth(int month, int year)
    {
        var (success, message) = await _menuService.GenerateMonthAsync(month, year);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index), new { month, year });
    }
}
