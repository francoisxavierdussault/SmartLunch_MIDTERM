using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Administrator,SuperAdmin")]
public class AdminOrdersController : Controller
{
    private readonly IOrderService _orderService;
    private readonly ISchoolService _schoolService;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminOrdersController(
        IOrderService orderService,
        ISchoolService schoolService,
        UserManager<ApplicationUser> userManager)
    {
        _orderService = orderService;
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

        var currentUser = await _userManager.GetUserAsync(User);
        return currentUser?.SchoolId;
    }

    public async Task<IActionResult> Index(DateOnly? date, int? schoolId)
    {
        var effectiveSchoolId = await ResolveScopedSchoolIdAsync(schoolId);
        if (!effectiveSchoolId.HasValue)
        {
            TempData["Error"] = "Aucune école n'est associée à votre compte administrateur.";
            return RedirectToAction("Index", "Home");
        }

        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var viewModel = await _orderService.GetDailyReportAsync(effectiveSchoolId.Value, targetDate);
        viewModel.IsSuperAdmin = User.IsInRole("SuperAdmin");
        if (viewModel.IsSuperAdmin)
        {
            viewModel.QuickSchools = await _schoolService.GetSchoolsWithActivityFirstAsync(30);
        }

        return View(viewModel);
    }

    public async Task<IActionResult> EmergencyCancel(DateOnly? date, int? schoolId)
    {
        var effectiveSchoolId = await ResolveScopedSchoolIdAsync(schoolId);
        if (!effectiveSchoolId.HasValue)
        {
            TempData["Error"] = "Aucune école n'est associée à votre compte administrateur.";
            return RedirectToAction("Index", "Home");
        }

        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var model = await _orderService.BuildEmergencyCancelAsync(effectiveSchoolId.Value, targetDate);
        model.IsSuperAdmin = User.IsInRole("SuperAdmin");
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EmergencyCancel(EmergencyCancelViewModel model)
    {
        var effectiveSchoolId = await ResolveScopedSchoolIdAsync(model.SchoolId > 0 ? model.SchoolId : null);
        if (!effectiveSchoolId.HasValue)
        {
            TempData["Error"] = "Aucune école n'est associée à votre compte administrateur.";
            return RedirectToAction("Index", "Home");
        }

        if (!ModelState.IsValid)
        {
            model.SchoolId = effectiveSchoolId.Value;
            model.IsSuperAdmin = User.IsInRole("SuperAdmin");
            return View(model);
        }

        var (refundCount, totalRefunded) = await _orderService.EmergencyCancelDayAsync(effectiveSchoolId.Value, model.Date, model.Reason);
        TempData["Success"] = $"Journée du {model.Date:dd/MM/yyyy} fermée avec succès pour cette école ! {refundCount} commande(s) annulée(s) et un total de {totalRefunded:C2} crédité aux parents.";
        return RedirectToAction(nameof(Index), new
        {
            date = model.Date,
            schoolId = User.IsInRole("SuperAdmin") ? effectiveSchoolId : null
        });
    }
}
