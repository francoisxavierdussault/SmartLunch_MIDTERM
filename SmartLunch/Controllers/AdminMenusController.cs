using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Administrator,SuperAdmin")]
public class AdminMenusController : Controller
{
    private readonly IMenuService _menuService;
    private readonly ISchoolService _schoolService;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminMenusController(
        IMenuService menuService,
        ISchoolService schoolService,
        UserManager<ApplicationUser> userManager)
    {
        _menuService = menuService;
        _schoolService = schoolService;
        _userManager = userManager;
    }

    private async Task<int?> ResolveScopedSchoolIdAsync(int? requestedSchoolId)
    {
        if (User.IsInRole("SuperAdmin"))
        {
            if (requestedSchoolId.HasValue && await _schoolService.GetSchoolByIdAsync(requestedSchoolId.Value) != null)
            {
                return requestedSchoolId.Value;
            }
            return await _schoolService.GetDefaultSchoolIdAsync();
        }

        // Un administrateur d'école ne peut accéder QU'À son école
        var currentUser = await _userManager.GetUserAsync(User);
        return currentUser?.SchoolId;
    }

    public async Task<IActionResult> Index(int? month, int? year, int? schoolId)
    {
        var effectiveSchoolId = await ResolveScopedSchoolIdAsync(schoolId);
        if (!effectiveSchoolId.HasValue)
        {
            TempData["Error"] = "Aucune école n'est associée à votre compte administrateur.";
            return RedirectToAction("Index", "Home");
        }

        var today = DateTime.Today;
        var viewModel = await _menuService.GetMonthMenusAsync(effectiveSchoolId.Value, month ?? today.Month, year ?? today.Year);
        viewModel.IsSuperAdmin = User.IsInRole("SuperAdmin");
        if (viewModel.IsSuperAdmin)
        {
            viewModel.QuickSchools = await _schoolService.GetSchoolsWithActivityFirstAsync(30);
        }

        return View(viewModel);
    }

    public async Task<IActionResult> Plan(DateOnly? date, int? schoolId)
    {
        var effectiveSchoolId = await ResolveScopedSchoolIdAsync(schoolId);
        if (!effectiveSchoolId.HasValue)
        {
            TempData["Error"] = "Aucune école n'est associée à votre compte administrateur.";
            return RedirectToAction("Index", "Home");
        }

        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var model = await _menuService.BuildPlanFormAsync(effectiveSchoolId.Value, targetDate);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Plan(AdminPlanMenuViewModel model)
    {
        var effectiveSchoolId = await ResolveScopedSchoolIdAsync(model.SchoolId > 0 ? model.SchoolId : null);
        if (!effectiveSchoolId.HasValue)
        {
            TempData["Error"] = "Aucune école n'est associée à votre compte administrateur.";
            return RedirectToAction("Index", "Home");
        }

        var (success, error) = await _menuService.SavePlanAsync(effectiveSchoolId.Value, model);
        if (!success)
        {
            if (!string.IsNullOrEmpty(error))
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return View(model);
        }

        TempData["Success"] = $"Le menu pour le {model.MenuDate:dd/MM/yyyy} a été enregistré avec succès.";
        return RedirectToAction(nameof(Index), new
        {
            month = model.MenuDate.Month,
            year = model.MenuDate.Year,
            schoolId = User.IsInRole("SuperAdmin") ? effectiveSchoolId : null
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateMonth(int month, int year, int? schoolId)
    {
        var effectiveSchoolId = await ResolveScopedSchoolIdAsync(schoolId);
        if (!effectiveSchoolId.HasValue)
        {
            TempData["Error"] = "Aucune école n'est associée à votre compte administrateur.";
            return RedirectToAction("Index", "Home");
        }

        var (success, message) = await _menuService.GenerateMonthAsync(effectiveSchoolId.Value, month, year);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index), new
        {
            month,
            year,
            schoolId = User.IsInRole("SuperAdmin") ? effectiveSchoolId : null
        });
    }
}
