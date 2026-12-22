using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Administrator,SuperAdmin")]
public class AdminUsersController : Controller
{
    private readonly IUserService _userService;
    private readonly ISchoolService _schoolService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public AdminUsersController(
        IUserService userService,
        ISchoolService schoolService,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _userService = userService;
        _schoolService = schoolService;
        _userManager = userManager;
        _signInManager = signInManager;
    }

    private string CurrentUserId => _userManager.GetUserId(User) ?? string.Empty;
    private bool IsSuperAdmin => User.IsInRole("SuperAdmin");

    private async Task<int?> GetCurrentAdminSchoolIdAsync()
    {
        if (IsSuperAdmin) return null;
        var currentUser = await _userManager.GetUserAsync(User);
        return currentUser?.SchoolId;
    }

    public async Task<IActionResult> Index(int? schoolId)
    {
        int? scopeSchoolId = IsSuperAdmin ? schoolId : await GetCurrentAdminSchoolIdAsync();
        var viewModel = await _userService.GetUsersOverviewAsync(CurrentUserId, scopeSchoolId, IsSuperAdmin);

        if (IsSuperAdmin)
        {
            viewModel.QuickSchools = await _schoolService.GetSchoolsWithActivityFirstAsync(30);
        }

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? schoolId)
    {
        var adminSchoolId = await GetCurrentAdminSchoolIdAsync();
        int? preselectedSchoolId = IsSuperAdmin ? schoolId : adminSchoolId;

        var model = new AdminCreateUserViewModel
        {
            IsSuperAdmin = IsSuperAdmin,
            SchoolId = preselectedSchoolId,
            AvailableCities = IsSuperAdmin ? await _schoolService.GetDistinctCitiesAsync() : new List<string>()
        };

        if (preselectedSchoolId.HasValue)
        {
            var school = await _schoolService.GetSchoolByIdAsync(preselectedSchoolId.Value);
            if (school != null)
            {
                model.SelectedSchoolName = school.Name;
                model.SelectedSchoolDetails = $"{school.SchoolBoard} · {school.City}";
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminCreateUserViewModel model)
    {
        model.IsSuperAdmin = IsSuperAdmin;
        var adminSchoolId = await GetCurrentAdminSchoolIdAsync();

        if (!ModelState.IsValid)
        {
            await PopulateCreateFormExtrasAsync(model, adminSchoolId);
            return View(model);
        }

        var (success, fieldError, errors, message) = await _userService.CreateUserAsync(model, adminSchoolId, IsSuperAdmin);
        if (!success)
        {
            if (!string.IsNullOrEmpty(fieldError))
            {
                ModelState.AddModelError(nameof(model.Email), fieldError);
            }
            foreach (var err in errors)
            {
                ModelState.AddModelError(string.Empty, err);
            }
            await PopulateCreateFormExtrasAsync(model, adminSchoolId);
            return View(model);
        }

        TempData["Success"] = message;
        return RedirectToAction(nameof(Index), new { schoolId = IsSuperAdmin ? model.SchoolId : null });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCredit(AdminBalanceAdjustmentViewModel model, int? returnSchoolId)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Montant invalide. Veuillez saisir une valeur entre 0,01 $ et 5 000,00 $.";
            return RedirectToAction(nameof(Index), new { schoolId = IsSuperAdmin ? returnSchoolId : null });
        }

        var adminSchoolId = await GetCurrentAdminSchoolIdAsync();
        var (success, message) = await _userService.AddCreditAsync(model.UserId, model.Amount, adminSchoolId, IsSuperAdmin, model.Reason);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index), new { schoolId = IsSuperAdmin ? returnSchoolId : null });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateBalance(AdminSetBalanceViewModel model, int? returnSchoolId)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Solde invalide. Veuillez saisir une valeur entre 0,00 $ et 5 000,00 $.";
            return RedirectToAction(nameof(Index), new { schoolId = IsSuperAdmin ? returnSchoolId : null });
        }

        var adminSchoolId = await GetCurrentAdminSchoolIdAsync();
        var (success, message) = await _userService.UpdateBalanceAsync(model.UserId, model.NewBalance, adminSchoolId, IsSuperAdmin, model.Reason);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index), new { schoolId = IsSuperAdmin ? returnSchoolId : null });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> ChangePassword(AdminChangePasswordViewModel model)
    {
        if (IsSuperAdmin)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault() ?? "Données invalides pour le changement de mot de passe.";
            TempData["Error"] = firstError;
            return RedirectToAction(nameof(Index));
        }

        var adminSchoolId = await GetCurrentAdminSchoolIdAsync();
        var (success, message) = await _userService.ChangeUserPasswordAsync(
            model.UserId,
            model.NewPassword,
            adminSchoolId,
            IsSuperAdmin);

        if (success && model.UserId == CurrentUserId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                await _signInManager.RefreshSignInAsync(currentUser);
            }
        }

        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var adminSchoolId = await GetCurrentAdminSchoolIdAsync();
        var (success, message) = await _userService.DeleteUserAsync(id, CurrentUserId, adminSchoolId, IsSuperAdmin);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateCreateFormExtrasAsync(AdminCreateUserViewModel model, int? adminSchoolId)
    {
        model.IsSuperAdmin = IsSuperAdmin;
        if (IsSuperAdmin)
        {
            model.AvailableCities = await _schoolService.GetDistinctCitiesAsync();
        }

        var targetSchoolId = IsSuperAdmin ? model.SchoolId : adminSchoolId;
        if (targetSchoolId.HasValue)
        {
            var school = await _schoolService.GetSchoolByIdAsync(targetSchoolId.Value);
            if (school != null)
            {
                model.SelectedSchoolName = school.Name;
                model.SelectedSchoolDetails = $"{school.SchoolBoard} · {school.City}";
            }
        }
    }
}
