using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;

namespace SmartLunch.Services;

public interface IUserService
{
    Task<AdminUsersIndexViewModel> GetUsersOverviewAsync(string currentUserId, int? scopeSchoolId, bool isSuperAdmin);
    Task<(bool Success, string? FieldError, List<string> Errors, string Message)> CreateUserAsync(AdminCreateUserViewModel model, int? enforcedSchoolId, bool isSuperAdmin);
    Task<(bool Success, string Message)> AddCreditAsync(string userId, decimal amount, int? enforcedSchoolId, bool isSuperAdmin, string? reason = null);
    Task<(bool Success, string Message)> UpdateBalanceAsync(string userId, decimal newBalance, int? enforcedSchoolId, bool isSuperAdmin, string? reason = null);
    Task<(bool Success, string Message)> ChangeUserPasswordAsync(string userId, string newPassword, int? directorSchoolId, bool isSuperAdmin);
    Task<(bool Success, string Message)> DeleteUserAsync(string userId, string currentUserId, int? enforcedSchoolId, bool isSuperAdmin);
}

public class UserService : IUserService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public UserService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<AdminUsersIndexViewModel> GetUsersOverviewAsync(string currentUserId, int? scopeSchoolId, bool isSuperAdmin)
    {
        var query =
            from u in _context.Users.AsNoTracking()
            join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId into urGroup
            from ur in urGroup.DefaultIfEmpty()
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id into rGroup
            from r in rGroup.DefaultIfEmpty()
            join s in _context.Schools.AsNoTracking() on u.SchoolId equals s.Id into sGroup
            from s in sGroup.DefaultIfEmpty()
            select new AdminUserItemViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Role = r != null && r.Name != null ? r.Name : "Parent",
                SchoolId = u.SchoolId,
                SchoolName = s != null ? s.Name : null,
                SchoolCity = s != null ? s.City : null,
                CreditBalance = u.CreditBalance,
                ChildrenCount = u.Children.Count
            };

        if (!isSuperAdmin)
        {
            query = query.Where(u => u.SchoolId == scopeSchoolId && u.Role != "SuperAdmin");
        }
        else if (scopeSchoolId.HasValue)
        {
            query = query.Where(u => u.SchoolId == scopeSchoolId.Value);
        }

        var users = await query
            .OrderBy(u => u.Role == "SuperAdmin" ? 0 : (u.Role == "Administrator" ? 1 : 2))
            .ThenBy(u => u.FullName)
            .ToListAsync();

        string? scopeSchoolName = null;
        if (scopeSchoolId.HasValue)
        {
            scopeSchoolName = await _context.Schools
                .AsNoTracking()
                .Where(s => s.Id == scopeSchoolId.Value)
                .Select(s => s.Name)
                .FirstOrDefaultAsync();
        }

        return new AdminUsersIndexViewModel
        {
            CurrentUserId = currentUserId,
            IsSuperAdmin = isSuperAdmin,
            CanChangePasswords = !isSuperAdmin,
            FilterSchoolId = scopeSchoolId,
            ScopeSchoolName = scopeSchoolName,
            Users = users
        };
    }

    public async Task<(bool Success, string? FieldError, List<string> Errors, string Message)> CreateUserAsync(
        AdminCreateUserViewModel model,
        int? enforcedSchoolId,
        bool isSuperAdmin)
    {
        var email = model.Email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(email) != null)
        {
            return (false, "Un compte existe déjà avec ce courriel.", new List<string>(), string.Empty);
        }

        string roleToAssign = model.Role switch
        {
            "SuperAdmin" when isSuperAdmin => "SuperAdmin",
            "Administrator" => "Administrator",
            _ => "Parent"
        };

        int? assignedSchoolId = roleToAssign == "SuperAdmin"
            ? null
            : (isSuperAdmin ? model.SchoolId : enforcedSchoolId);

        if (roleToAssign != "SuperAdmin")
        {
            if (!assignedSchoolId.HasValue || !await _context.Schools.AsNoTracking().AnyAsync(s => s.Id == assignedSchoolId.Value))
            {
                return (false, null, new List<string> { "Veuillez sélectionner une école primaire valide pour ce compte." }, string.Empty);
            }
        }

        var initialCredit = Math.Round(model.InitialCredit, 2);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            EmailConfirmed = true,
            CreditBalance = initialCredit,
            SchoolId = assignedSchoolId
        };

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            return (false, null, result.Errors.Select(e => e.Description).ToList(), string.Empty);
        }

        if (!await _roleManager.RoleExistsAsync(roleToAssign))
        {
            await _roleManager.CreateAsync(new IdentityRole(roleToAssign));
        }
        await _userManager.AddToRoleAsync(user, roleToAssign);

        if (initialCredit > 0)
        {
            _context.CreditTransactions.Add(new CreditTransaction
            {
                ParentId = user.Id,
                Amount = initialCredit,
                Type = "Added",
                CreatedAt = DateTime.UtcNow,
                Description = "Crédit initial ajouté par l'administrateur"
            });
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        return (true, null, new List<string>(), $"Le compte de {user.FullName} ({roleToAssign}) a été créé.");
    }

    public async Task<(bool Success, string Message)> AddCreditAsync(
        string userId,
        decimal amount,
        int? enforcedSchoolId,
        bool isSuperAdmin,
        string? reason = null)
    {
        amount = Math.Round(amount, 2);
        if (amount <= 0 || amount > 5000.00m)
        {
            return (false, "Le montant du crédit doit être compris entre 0,01 $ et 5 000,00 $.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return (false, "Compte introuvable.");
        }

        if (!isSuperAdmin && user.SchoolId != enforcedSchoolId)
        {
            return (false, "Action non autorisée : ce compte appartient à une autre école.");
        }

        var suffix = string.IsNullOrWhiteSpace(reason) ? string.Empty : $" — {reason.Trim()}";

        await using var transaction = await _context.Database.BeginTransactionAsync();

        user.CreditBalance += amount;
        _context.CreditTransactions.Add(new CreditTransaction
        {
            ParentId = user.Id,
            Amount = amount,
            Type = "Added",
            CreatedAt = DateTime.UtcNow,
            Description = $"Crédit ajouté par l'administrateur{suffix}"
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Un crédit de {amount:C2} a été ajouté au compte de {user.FullName} (nouveau solde : {user.CreditBalance:C2}).");
    }

    public async Task<(bool Success, string Message)> UpdateBalanceAsync(
        string userId,
        decimal newBalance,
        int? enforcedSchoolId,
        bool isSuperAdmin,
        string? reason = null)
    {
        newBalance = Math.Round(newBalance, 2);
        if (newBalance < 0 || newBalance > 5000.00m)
        {
            return (false, "Le nouveau solde doit être compris entre 0,00 $ et 5 000,00 $.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return (false, "Compte introuvable.");
        }

        if (!isSuperAdmin && user.SchoolId != enforcedSchoolId)
        {
            return (false, "Action non autorisée : ce compte appartient à une autre école.");
        }

        var oldBalance = user.CreditBalance;
        var delta = newBalance - oldBalance;
        if (delta == 0)
        {
            return (true, $"Le solde de {user.FullName} est déjà de {newBalance:C2}.");
        }

        var suffix = string.IsNullOrWhiteSpace(reason) ? string.Empty : $" — {reason.Trim()}";

        await using var transaction = await _context.Database.BeginTransactionAsync();

        user.CreditBalance = newBalance;
        _context.CreditTransactions.Add(new CreditTransaction
        {
            ParentId = user.Id,
            Amount = Math.Abs(delta),
            Type = delta > 0 ? "Added" : "Used",
            CreatedAt = DateTime.UtcNow,
            Description = $"Ajustement du solde par l'administrateur ({oldBalance:C2} → {newBalance:C2}){suffix}"
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Le solde de {user.FullName} a été modifié : {oldBalance:C2} → {newBalance:C2}.");
    }

    public async Task<(bool Success, string Message)> ChangeUserPasswordAsync(
        string userId,
        string newPassword,
        int? directorSchoolId,
        bool isSuperAdmin)
    {
        if (isSuperAdmin)
        {
            return (false, "Action réservée exclusivement aux directeurs d'école.");
        }

        if (!directorSchoolId.HasValue)
        {
            return (false, "Action non autorisée : aucune école n'est associée à votre compte directeur.");
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4 || newPassword.Length > 100)
        {
            return (false, "Le nouveau mot de passe doit comporter entre 4 et 100 caractères.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return (false, "Compte introuvable.");
        }

        if (user.SchoolId != directorSchoolId.Value || await _userManager.IsInRoleAsync(user, "SuperAdmin"))
        {
            return (false, "Action non autorisée : vous ne pouvez modifier le mot de passe que des comptes de votre école.");
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            var details = string.Join(" ", result.Errors.Select(e => e.Description));
            return (false, $"Impossible de modifier le mot de passe : {details}");
        }

        return (true, $"Le mot de passe du compte de {user.FullName} a été mis à jour.");
    }

    public async Task<(bool Success, string Message)> DeleteUserAsync(
        string userId,
        string currentUserId,
        int? enforcedSchoolId,
        bool isSuperAdmin)
    {
        if (userId == currentUserId)
        {
            return (false, "Vous ne pouvez pas supprimer votre propre compte.");
        }

        var user = await _context.Users
            .Include(u => u.Children)
                .ThenInclude(c => c.Orders)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            return (false, "Compte introuvable.");
        }

        if (!isSuperAdmin)
        {
            if (user.SchoolId != enforcedSchoolId || await _userManager.IsInRoleAsync(user, "SuperAdmin"))
            {
                return (false, "Action non autorisée : vous ne pouvez gérer que les comptes de votre école.");
            }
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var orders = user.Children.SelectMany(c => c.Orders).ToList();
        if (orders.Any())
        {
            _context.Orders.RemoveRange(orders);
            await _context.SaveChangesAsync();
        }

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return (false, "Impossible de supprimer ce compte.");
        }

        await transaction.CommitAsync();
        return (true, $"Le compte de {user.FullName} a été supprimé.");
    }
}
