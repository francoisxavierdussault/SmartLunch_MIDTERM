using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Administrator")]
public class AdminUsersController : Controller
{
    private readonly IUserService _userService;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminUsersController(IUserService userService, UserManager<ApplicationUser> userManager)
    {
        _userService = userService;
        _userManager = userManager;
    }

    private string CurrentUserId => _userManager.GetUserId(User) ?? string.Empty;

    public async Task<IActionResult> Index()
    {
        var viewModel = await _userService.GetUsersOverviewAsync(CurrentUserId);
        return View(viewModel);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new AdminCreateUserViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminCreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (success, fieldError, errors, message) = await _userService.CreateUserAsync(model);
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
            return View(model);
        }

        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCredit(string id, decimal amount)
    {
        var (success, message) = await _userService.AddCreditAsync(id, amount);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var (success, message) = await _userService.DeleteUserAsync(id, CurrentUserId);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }
}
