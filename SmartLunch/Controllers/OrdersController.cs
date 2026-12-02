using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Parent")]
public class OrdersController : Controller
{
    private readonly IOrderService _orderService;
    private readonly UserManager<ApplicationUser> _userManager;

    public OrdersController(IOrderService orderService, UserManager<ApplicationUser> userManager)
    {
        _orderService = orderService;
        _userManager = userManager;
    }

    private string CurrentUserId => _userManager.GetUserId(User) ?? string.Empty;

    public async Task<IActionResult> Calendar(int? childId, int? month, int? year)
    {
        var viewModel = await _orderService.BuildParentCalendarAsync(CurrentUserId, childId, month, year);
        if (viewModel == null)
        {
            TempData["Info"] = "Veuillez d'abord inscrire un enfant pour pouvoir consulter les menus et commander.";
            return RedirectToAction("Create", "Children");
        }

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitBatchOrders(BatchOrderSubmissionModel model)
    {
        var (success, message) = await _orderService.SubmitBatchOrdersAsync(CurrentUserId, model);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Calendar), new { childId = model.ChildId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleFavorite(int childId, int mealId)
    {
        var (found, message) = await _orderService.ToggleFavoriteAsync(CurrentUserId, childId, mealId);
        if (!found) return Forbid();

        TempData["Success"] = message;
        return RedirectToAction(nameof(Calendar), new { childId });
    }

    public async Task<IActionResult> MyOrders(int? childId)
    {
        var viewModel = await _orderService.GetParentOrdersAsync(CurrentUserId, childId);
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(int id)
    {
        var (success, message) = await _orderService.CancelOrderAsync(CurrentUserId, id);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(MyOrders));
    }

    public async Task<IActionResult> Credits()
    {
        var viewModel = await _orderService.GetParentCreditsAsync(CurrentUserId);
        if (viewModel == null) return Challenge();

        return View(viewModel);
    }
}
