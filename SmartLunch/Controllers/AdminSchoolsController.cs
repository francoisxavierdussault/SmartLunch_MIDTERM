using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

[Authorize(Roles = "SuperAdmin")]
public class AdminSchoolsController : Controller
{
    private readonly ISchoolService _schoolService;
    private readonly IDemoDataService _demoDataService;

    public AdminSchoolsController(ISchoolService schoolService, IDemoDataService demoDataService)
    {
        _schoolService = schoolService;
        _demoDataService = demoDataService;
    }

    public async Task<IActionResult> Index(string? search, string? city, string? board, string? sector, int page = 1)
    {
        var viewModel = await _schoolService.GetDirectoryAsync(search, city, board, sector, page, pageSize: 25);
        return View(viewModel);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new SchoolFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SchoolFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (success, message, _) = await _schoolService.CreateSchoolAsync(model);
        if (!success)
        {
            ModelState.AddModelError(string.Empty, message);
            return View(model);
        }

        TempData["Success"] = message;
        return RedirectToAction(nameof(Index), new { search = model.Name });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var school = await _schoolService.GetSchoolByIdAsync(id);
        if (school == null) return NotFound();

        var model = new SchoolFormViewModel
        {
            Id = school.Id,
            Name = school.Name,
            SchoolBoard = school.SchoolBoard,
            Sector = school.Sector,
            City = school.City,
            Address = school.Address,
            PostalCode = school.PostalCode,
            MeqCode = school.MeqCode,
            IsActive = school.IsActive
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SchoolFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid) return View(model);

        var (success, message) = await _schoolService.UpdateSchoolAsync(id, model);
        if (!success) return NotFound();

        TempData["Success"] = message;
        return RedirectToAction(nameof(Index), new { search = model.Name });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var (success, message) = await _schoolService.ToggleActiveAsync(id);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateRandomData()
    {
        var (success, message) = await _demoDataService.GenerateRandomDataAsync();
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }
}
