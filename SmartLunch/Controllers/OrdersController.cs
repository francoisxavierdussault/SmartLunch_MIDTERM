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
    private readonly ICreditTopUpService _creditTopUpService;
    private readonly UserManager<ApplicationUser> _userManager;

    public OrdersController(
        IOrderService orderService,
        ICreditTopUpService creditTopUpService,
        UserManager<ApplicationUser> userManager)
    {
        _orderService = orderService;
        _creditTopUpService = creditTopUpService;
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

        viewModel.PendingTopUpOrders = await _creditTopUpService.GetPendingTopUpOrdersAsync(CurrentUserId);
        viewModel.EnableDevValidation = _creditTopUpService.IsDevValidationEnabled;
        viewModel.IsStripeConfigured = _creditTopUpService.IsStripeConfigured;
        viewModel.IsPayPalConfigured = _creditTopUpService.IsPayPalConfigured;

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TopUpInterac([Bind(Prefix = "InteracTopUp")] InteracTopUpViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var viewModel = await _orderService.GetParentCreditsAsync(CurrentUserId);
            if (viewModel == null) return Challenge();

            viewModel.InteracTopUp = model;
            viewModel.PendingTopUpOrders = await _creditTopUpService.GetPendingTopUpOrdersAsync(CurrentUserId);
            viewModel.EnableDevValidation = _creditTopUpService.IsDevValidationEnabled;
            viewModel.IsStripeConfigured = _creditTopUpService.IsStripeConfigured;
            viewModel.IsPayPalConfigured = _creditTopUpService.IsPayPalConfigured;
            return View(nameof(Credits), viewModel);
        }

        var (success, message) = await _orderService.TopUpWithInteracAsync(CurrentUserId, model);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Credits));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCreditTopUp(AddCreditsInputModel model)
    {
        var (success, message, order) = await _creditTopUpService.CreateTopUpOrderAsync(
            CurrentUserId,
            model.Amount,
            model.PaymentProvider);

        if (!success || order == null)
        {
            TempData["Error"] = message;
            return RedirectToAction(nameof(Credits));
        }

        return RedirectToAction(nameof(CreditCheckout), new { id = order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> CreditCheckout(int id)
    {
        var order = await _creditTopUpService.GetParentTopUpOrderAsync(CurrentUserId, id);
        if (order == null)
        {
            TempData["Error"] = "Commande d'ajout de crédits introuvable.";
            return RedirectToAction(nameof(Credits));
        }

        var parent = await _userManager.FindByIdAsync(CurrentUserId);
        if (parent == null) return Challenge();

        var viewModel = new CreditCheckoutViewModel
        {
            Order = order,
            CurrentBalance = parent.CreditBalance,
            ProjectedBalance = parent.CreditBalance + order.Amount,
            EnableDevValidation = _creditTopUpService.IsDevValidationEnabled,
            IsProviderConfigured = _creditTopUpService.IsProviderConfigured(order.PaymentProvider)
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ValidateCreditTopUpDev(int id)
    {
        var (success, message) = await _creditTopUpService.CompleteTopUpOrderDevAsync(CurrentUserId, id);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Credits));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickValidateCreditTopUpDev(AddCreditsInputModel model)
    {
        var (success, message) = await _creditTopUpService.CreateAndCompleteDevAsync(
            CurrentUserId,
            model.Amount,
            model.PaymentProvider);

        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Credits));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelCreditTopUp(int id)
    {
        var (success, message) = await _creditTopUpService.CancelTopUpOrderAsync(CurrentUserId, id);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Credits));
    }
}
