using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;

namespace SmartLunch.Services;

public interface IUserService
{
    Task<AdminUsersIndexViewModel> GetUsersOverviewAsync(string currentUserId);
    Task<(bool Success, string? FieldError, List<string> Errors, string Message)> CreateUserAsync(AdminCreateUserViewModel model);
    Task<(bool Success, string Message)> AddCreditAsync(string userId, decimal amount);
    Task<(bool Success, string Message)> DeleteUserAsync(string userId, string currentUserId);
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

    public async Task<AdminUsersIndexViewModel> GetUsersOverviewAsync(string currentUserId)
    {
        // Requête unique avec jointure sur les rôles (évite les requêtes N+1)
        var users = await (
            from u in _context.Users.AsNoTracking()
            join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId into urGroup
            from ur in urGroup.DefaultIfEmpty()
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id into rGroup
            from r in rGroup.DefaultIfEmpty()
            orderby u.FullName
            select new AdminUserItemViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Role = r != null && r.Name != null ? r.Name : "Parent",
                CreditBalance = u.CreditBalance,
                ChildrenCount = u.Children.Count
            }
        ).ToListAsync();

        return new AdminUsersIndexViewModel
        {
            CurrentUserId = currentUserId,
            Users = users
        };
    }

    public async Task<(bool Success, string? FieldError, List<string> Errors, string Message)> CreateUserAsync(AdminCreateUserViewModel model)
    {
        var email = model.Email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(email) != null)
        {
            return (false, "Un compte existe déjà avec ce courriel.", new List<string>(), string.Empty);
        }

        var roleToAssign = model.Role == "Administrator" ? "Administrator" : "Parent";
        var initialCredit = roleToAssign == "Parent" ? model.InitialCredit : 0.00m;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            EmailConfirmed = true,
            CreditBalance = initialCredit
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

    public async Task<(bool Success, string Message)> AddCreditAsync(string userId, decimal amount)
    {
        if (amount <= 0)
        {
            return (false, "Le montant du crédit doit être supérieur à 0 $.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return (false, "Compte introuvable.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        user.CreditBalance += amount;
        _context.CreditTransactions.Add(new CreditTransaction
        {
            ParentId = user.Id,
            Amount = amount,
            Type = "Added",
            CreatedAt = DateTime.UtcNow,
            Description = "Crédit ajouté par l'administrateur"
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Un crédit de {amount:C2} a été ajouté au compte de {user.FullName}.");
    }

    public async Task<(bool Success, string Message)> DeleteUserAsync(string userId, string currentUserId)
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

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Supprime les commandes liées aux enfants avant le compte (DeleteBehavior.Restrict)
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
