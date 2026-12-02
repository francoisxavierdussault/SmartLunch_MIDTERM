using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "Parent")]
public class ChildrenController : Controller
{
    private readonly IChildService _childService;
    private readonly UserManager<ApplicationUser> _userManager;

    public ChildrenController(IChildService childService, UserManager<ApplicationUser> userManager)
    {
        _childService = childService;
        _userManager = userManager;
    }

    private string CurrentUserId => _userManager.GetUserId(User) ?? string.Empty;

    public async Task<IActionResult> Index()
    {
        var children = await _childService.GetChildrenByParentAsync(CurrentUserId);
        return View(children);
    }

    public async Task<IActionResult> Create()
    {
        var model = await _childService.BuildCreateFormAsync();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ChildFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var child = await _childService.CreateChildAsync(CurrentUserId, model);
        TempData["Success"] = $"L'enfant {child.FirstName} {child.LastName} a été inscrit avec succès.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var model = await _childService.BuildEditFormAsync(id, CurrentUserId);
        if (model == null) return NotFound();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ChildFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid) return View(model);

        var child = await _childService.UpdateChildAsync(id, CurrentUserId, model);
        if (child == null) return NotFound();

        TempData["Success"] = $"Le profil de {child.FirstName} a été mis à jour avec succès.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var child = await _childService.DeleteChildAsync(id, CurrentUserId);
        if (child == null) return NotFound();

        TempData["Success"] = $"L'enfant {child.FirstName} a été retiré.";
        return RedirectToAction(nameof(Index));
    }
}
