using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Administrator")]
public class AdminOrdersController : Controller
{
    private readonly IOrderService _orderService;

    public AdminOrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    public async Task<IActionResult> Index(DateOnly? date)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var viewModel = await _orderService.GetDailyReportAsync(targetDate);
        return View(viewModel);
    }

    public async Task<IActionResult> EmergencyCancel(DateOnly? date)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var model = await _orderService.BuildEmergencyCancelAsync(targetDate);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EmergencyCancel(EmergencyCancelViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (refundCount, totalRefunded) = await _orderService.EmergencyCancelDayAsync(model.Date, model.Reason);
        TempData["Success"] = $"Journée du {model.Date:dd/MM/yyyy} fermée avec succès ! {refundCount} commande(s) annulée(s) et un total de {totalRefunded:C2} crédité aux parents.";
        return RedirectToAction(nameof(Index), new { date = model.Date });
    }
}
