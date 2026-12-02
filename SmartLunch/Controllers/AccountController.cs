using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;
using SmartLunch.Services;

namespace SmartLunch.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
    private readonly IEmailService _emailService;
    private readonly ISchoolService _schoolService;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IEmailService emailService,
        ISchoolService schoolService)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _roleManager = roleManager;
        _passwordHasher = passwordHasher;
        _emailService = emailService;
        _schoolService = schoolService;
    }

    [HttpGet]
    public async Task<IActionResult> SearchSchools(string? q, string? city, string? sector)
    {
        var schools = await _schoolService.SearchActiveSchoolsAsync(q, city, sector, limit: 40);
        return Json(schools);
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);
        var userName = user?.UserName ?? email;

        var result = await _signInManager.PasswordSignInAsync(userName, model.Password, model.RememberMe, lockoutOnFailure: false);
        if (result.Succeeded)
        {
            if (user != null)
            {
                // Met à niveau automatiquement un ancien hachage vers le format PBKDF2-SHA512 actuel
                if (!SmartLunchPasswordHasher.IsCurrentHashFormat(user.PasswordHash))
                {
                    user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);
                    await _userManager.UpdateAsync(user);
                }

                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Contains("SuperAdmin"))
                {
                    return RedirectToAction("Index", "AdminSchools");
                }
                if (roles.Contains("Administrator"))
                {
                    return RedirectToAction("Index", "AdminOrders");
                }
                return RedirectToAction("Calendar", "Orders");
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction("Index", "Home");
        }

        if (result.IsNotAllowed && user != null && !user.EmailConfirmed)
        {
            ModelState.AddModelError(string.Empty, "Votre adresse courriel n'est pas encore vérifiée. Consultez votre boîte de réception ou demandez un nouveau lien.");
            ViewData["ShowResendLink"] = true;
            ViewData["UnconfirmedEmail"] = user.Email;
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Courriel ou mot de passe incorrect.");
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Register()
    {
        var model = new RegisterViewModel
        {
            AvailableCities = await _schoolService.GetDistinctCitiesAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        model.AvailableCities = await _schoolService.GetDistinctCitiesAsync();

        School? selectedSchool = null;
        if (model.SchoolId.HasValue && model.SchoolId.Value > 0)
        {
            selectedSchool = await _schoolService.GetSchoolByIdAsync(model.SchoolId.Value);
            if (selectedSchool == null || !selectedSchool.IsActive)
            {
                ModelState.AddModelError(nameof(model.SchoolId), "L'école sélectionnée est invalide ou inactive.");
            }
            else
            {
                model.SelectedSchoolName = selectedSchool.Name;
                model.SelectedSchoolDetails = $"{selectedSchool.SchoolBoard} · {selectedSchool.City}";
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(email) != null)
        {
            ModelState.AddModelError(nameof(model.Email), "Un compte existe déjà avec ce courriel.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            EmailConfirmed = false,
            CreditBalance = 0.00m,
            SchoolId = selectedSchool!.Id
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            var roleToAssign = model.Role == "Administrator" ? "Administrator" : "Parent";
            if (!await _roleManager.RoleExistsAsync(roleToAssign))
            {
                await _roleManager.CreateAsync(new IdentityRole(roleToAssign));
            }
            await _userManager.AddToRoleAsync(user, roleToAssign);

            var (sendResult, verificationUrl) = await SendVerificationLinkAsync(user);
            if (sendResult.UsedDevFallback)
            {
                TempData["DevVerificationUrl"] = verificationUrl;
                TempData["UsedDevFallback"] = true;
            }
            else if (!sendResult.Success)
            {
                TempData["DeliveryError"] = sendResult.ErrorMessage ?? "L'envoi du courriel de vérification a échoué.";
            }

            return RedirectToAction(nameof(RegisterConfirmation), new { email = user.Email });
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, TranslateIdentityError(error));
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult RegisterConfirmation(string? email)
    {
        var viewModel = new RegisterConfirmationViewModel
        {
            Email = email ?? string.Empty,
            IsResendConfigured = _emailService.IsResendConfigured,
            UsedDevFallback = TempData["UsedDevFallback"] as bool? == true,
            DevVerificationUrl = TempData["DevVerificationUrl"] as string,
            DeliveryError = TempData["DeliveryError"] as string
        };

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
        {
            ViewData["StatusMessage"] = "Lien de vérification invalide ou incomplet.";
            return View();
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            ViewData["StatusMessage"] = "Impossible de trouver le compte associé à ce lien.";
            return View();
        }

        if (user.EmailConfirmed)
        {
            TempData["Info"] = "Votre adresse courriel est déjà vérifiée. Vous pouvez vous connecter.";
            return RedirectToAction(nameof(Login));
        }

        string decodedCode;
        try
        {
            decodedCode = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            ViewData["StatusMessage"] = "Le jeton de vérification est invalide ou corrompu.";
            return View();
        }

        var confirmResult = await _userManager.ConfirmEmailAsync(user, decodedCode);
        if (confirmResult.Succeeded)
        {
            TempData["Success"] = "Votre adresse courriel a été vérifiée avec succès ! Vous pouvez maintenant vous connecter.";
            return RedirectToAction(nameof(Login));
        }

        ViewData["StatusMessage"] = "Ce lien de vérification est invalide ou expiré. Veuillez en demander un nouveau.";
        return View();
    }

    [HttpGet]
    public IActionResult ResendEmailConfirmation(string? email = null)
    {
        return View(new ResendEmailConfirmationViewModel { Email = email ?? string.Empty });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendEmailConfirmation(ResendEmailConfirmationViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);

        if (user != null && !user.EmailConfirmed)
        {
            var (sendResult, verificationUrl) = await SendVerificationLinkAsync(user);
            if (sendResult.UsedDevFallback)
            {
                TempData["DevVerificationUrl"] = verificationUrl;
                TempData["UsedDevFallback"] = true;
                return RedirectToAction(nameof(RegisterConfirmation), new { email = user.Email });
            }

            if (!sendResult.Success)
            {
                TempData["DeliveryError"] = sendResult.ErrorMessage ?? "L'envoi du courriel de vérification a échoué.";
                return RedirectToAction(nameof(RegisterConfirmation), new { email = user.Email });
            }
        }

        // Message générique pour éviter l'énumération d'adresses courriel
        TempData["Success"] = "Si un compte non vérifié correspond à cette adresse, un nouveau courriel de vérification vient d'être envoyé.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private async Task<(EmailSendResult Result, string VerificationUrl)> SendVerificationLinkAsync(ApplicationUser user)
    {
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var verificationUrl = Url.Action(
            nameof(ConfirmEmail),
            "Account",
            new { userId = user.Id, code = encodedCode },
            protocol: Request.Scheme) ?? string.Empty;

        var idempotencyKey = $"verify-email/{user.Id}/{Guid.NewGuid():N}";
        var sendResult = await _emailService.SendEmailVerificationAsync(
            user.Email ?? string.Empty,
            user.FullName,
            verificationUrl,
            idempotencyKey,
            HttpContext.RequestAborted);

        return (sendResult, verificationUrl);
    }

    private static string TranslateIdentityError(IdentityError error) => error.Code switch
    {
        "DuplicateEmail" or "DuplicateUserName" => "Un compte existe déjà avec ce courriel.",
        "PasswordTooShort" => "Le mot de passe doit contenir au moins 4 caractères.",
        "InvalidEmail" => "Le format du courriel est invalide.",
        _ => error.Description
    };
}
