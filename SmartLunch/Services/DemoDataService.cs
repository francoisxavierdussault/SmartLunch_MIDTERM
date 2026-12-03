using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;

namespace SmartLunch.Services;

public interface IDemoDataService
{
    Task<(bool Success, string Message)> GenerateRandomDataAsync(int schoolsCount = 6, int parentsPerSchool = 5);
}

public class DemoDataService : IDemoDataService
{
    private static readonly string[] ParentFirstNames =
    [
        "Sophie", "Mathieu", "Julie", "Alexandre", "Catherine", "Nicolas", "Isabelle",
        "Guillaume", "Valérie", "Sébastien", "Amélie", "Maxime", "Geneviève", "David",
        "Stéphanie", "Olivier", "Karine", "Patrick", "Mélanie", "Simon", "Nadia", "Éric",
        "Audrey", "Benoît", "Caroline", "Frédéric", "Véronique", "Jonathan", "Chantal", "Youssef"
    ];

    private static readonly string[] LastNames =
    [
        "Gagnon", "Roy", "Côté", "Bouchard", "Gauthier", "Morin", "Lavoie", "Fortin",
        "Gagné", "Ouellet", "Pelletier", "Bélanger", "Lévesque", "Bergeron", "Leblanc",
        "Paquette", "Girard", "Simard", "Boucher", "Caron", "Beaulieu", "Cloutier",
        "Poirier", "Nadeau", "Desjardins", "Fournier", "Lapointe", "Mercier", "Benali", "Nguyen"
    ];

    private static readonly string[] ChildFirstNames =
    [
        "Léo", "Alice", "Noah", "Florence", "Liam", "Olivia", "Thomas", "Charlotte",
        "William", "Charlie", "Édouard", "Livia", "Nathan", "Béatrice", "Jacob", "Romy",
        "Arthur", "Clara", "Raphaël", "Zoé", "Gabriel", "Éva", "Félix", "Mia",
        "Victor", "Juliette", "Samuel", "Maëlle", "Adam", "Sofia", "Louis", "Jade"
    ];

    private static readonly string[] FoodPreferences =
    [
        "", "", "", "Sans ketchup", "Sauce à part", "Sans oignons",
        "Portion normale", "Sans fromage", "Pas de mayonnaise", "Bien cuit",
        "Sans sauce épicée", "Beaucoup de légumes"
    ];

    private static readonly string[] Classes =
    [
        "M-01", "E-11", "E-12", "E-21", "E-22", "E-31", "E-32",
        "E-41", "E-42", "E-51", "E-52", "E-61", "E-62"
    ];

    private static readonly string[] PriorityCities =
    [
        "Laval", "Longueuil", "Brossard", "Terrebonne", "Repentigny", "Blainville", "Boucherville", "Montréal"
    ];

    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher<ApplicationUser> _passwordHasher;

    public DemoDataService(
        ApplicationDbContext context,
        IPasswordHasher<ApplicationUser> passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task<(bool Success, string Message)> GenerateRandomDataAsync(int schoolsCount = 6, int parentsPerSchool = 5)
    {
        var meals = await _context.Meals.AsNoTracking().ToListAsync();
        if (meals.Count < 3)
        {
            return (false, "Ajoutez au moins 3 repas au catalogue avant de générer des données aléatoires.");
        }

        var parentRoleId = await _context.Roles
            .AsNoTracking()
            .Where(r => r.Name == "Parent")
            .Select(r => r.Id)
            .FirstOrDefaultAsync();

        var adminRoleId = await _context.Roles
            .AsNoTracking()
            .Where(r => r.Name == "Administrator")
            .Select(r => r.Id)
            .FirstOrDefaultAsync();

        if (parentRoleId == null || adminRoleId == null)
        {
            return (false, "Les rôles Parent et Administrator sont introuvables.");
        }

        var allergies = await _context.Allergies.AsNoTracking().ToListAsync();
        var activeSchools = await _context.Schools
            .AsNoTracking()
            .Where(s => s.IsActive)
            .ToListAsync();

        if (!activeSchools.Any())
        {
            return (false, "Aucune école active trouvée.");
        }

        var rng = Random.Shared;
        var selectedSchools = new List<School>();
        var selectedIds = new HashSet<int>();

        foreach (var meq in new[] { "762032", "763117" })
        {
            var match = activeSchools.FirstOrDefault(s => s.MeqCode == meq);
            if (match != null && selectedIds.Add(match.Id))
            {
                selectedSchools.Add(match);
            }
        }

        foreach (var city in PriorityCities)
        {
            if (selectedSchools.Count >= schoolsCount) break;
            var cityCandidates = activeSchools
                .Where(s => s.City == city && !selectedIds.Contains(s.Id))
                .ToList();
            if (cityCandidates.Any())
            {
                var pick = cityCandidates[rng.Next(cityCandidates.Count)];
                if (selectedIds.Add(pick.Id))
                {
                    selectedSchools.Add(pick);
                }
            }
        }

        while (selectedSchools.Count < Math.Min(schoolsCount, activeSchools.Count))
        {
            var remaining = activeSchools.Where(s => !selectedIds.Contains(s.Id)).ToList();
            if (!remaining.Any()) break;
            var pick = remaining[rng.Next(remaining.Count)];
            selectedIds.Add(pick.Id);
            selectedSchools.Add(pick);
        }

        var existingEmails = (await _context.Users
            .AsNoTracking()
            .Where(u => u.Email != null)
            .Select(u => u.Email!.ToLower())
            .ToListAsync())
            .ToHashSet();

        var dummyUser = new ApplicationUser();
        string parentPasswordHash = _passwordHasher.HashPassword(dummyUser, "Parent123!");
        string adminPasswordHash = _passwordHasher.HashPassword(dummyUser, "Admin123!");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var nowUtc = DateTime.UtcNow;
        int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);

        int createdAdmins = 0;
        int createdParents = 0;
        int createdChildren = 0;
        int createdMenus = 0;
        int createdOrders = 0;
        int createdTopUps = 0;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        foreach (var school in selectedSchools)
        {
            bool hasAdmin = await (
                from u in _context.Users.AsNoTracking()
                join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                where u.SchoolId == school.Id && ur.RoleId == adminRoleId
                select u.Id
            ).AnyAsync();

            if (!hasAdmin)
            {
                var first = ParentFirstNames[rng.Next(ParentFirstNames.Length)];
                var last = LastNames[rng.Next(LastNames.Length)];
                var email = GenerateUniqueEmail(first, last, "dir.smartlunch.local", existingEmails, rng);

                var adminUser = CreateUserEntity($"Dir. {first} {last}", email, adminPasswordHash, school.Id, 0.00m);
                _context.Users.Add(adminUser);
                _context.UserRoles.Add(new IdentityUserRole<string> { UserId = adminUser.Id, RoleId = adminRoleId });
                createdAdmins++;
            }

            var existingMenus = await _context.DailyMenus
                .Where(dm => dm.SchoolId == school.Id && dm.MenuDate.Year == today.Year && dm.MenuDate.Month == today.Month)
                .Include(dm => dm.DailyMenuMeals)
                    .ThenInclude(dmm => dmm.Meal)
                .ToDictionaryAsync(dm => dm.MenuDate);

            var openMenus = new List<(DailyMenu Menu, List<Meal> Choices)>();
            for (int day = 1; day <= daysInMonth; day++)
            {
                var date = new DateOnly(today.Year, today.Month, day);
                if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;

                if (existingMenus.TryGetValue(date, out var existing))
                {
                    if (!existing.IsClosed)
                    {
                        var existingMeals = existing.DailyMenuMeals.Select(dmm => dmm.Meal).ToList();
                        if (existingMeals.Any())
                        {
                            openMenus.Add((existing, existingMeals));
                        }
                    }
                    continue;
                }

                bool isClosed = date.Month == 12 && date.Day == 25;
                var newMenu = new DailyMenu
                {
                    SchoolId = school.Id,
                    MenuDate = date,
                    IsClosed = isClosed
                };
                _context.DailyMenus.Add(newMenu);
                await _context.SaveChangesAsync();
                createdMenus++;

                if (!isClosed)
                {
                    var picked = meals.OrderBy(_ => rng.Next()).Take(3).ToList();
                    foreach (var m in picked)
                    {
                        _context.DailyMenuMeals.Add(new DailyMenuMeal { DailyMenuId = newMenu.Id, MealId = m.Id });
                    }
                    openMenus.Add((newMenu, picked));
                }
            }
            await _context.SaveChangesAsync();

            decimal[] topUpChoices = [25.00m, 50.00m, 75.00m, 100.00m];

            for (int p = 0; p < parentsPerSchool; p++)
            {
                var pFirst = ParentFirstNames[rng.Next(ParentFirstNames.Length)];
                var pLast = LastNames[rng.Next(LastNames.Length)];
                var email = GenerateUniqueEmail(pFirst, pLast, "demo.smartlunch.local", existingEmails, rng);

                decimal topUpAmount = topUpChoices[rng.Next(topUpChoices.Length)];
                decimal balance = topUpAmount;

                var parentUser = CreateUserEntity($"{pFirst} {pLast}", email, parentPasswordHash, school.Id, balance);
                _context.Users.Add(parentUser);
                _context.UserRoles.Add(new IdentityUserRole<string> { UserId = parentUser.Id, RoleId = parentRoleId });
                createdParents++;

                string provider = rng.Next(2) == 0 ? "Stripe" : "PayPal";
                string refCode = $"SL-CR-{today:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(3))}";
                var topUpTime = nowUtc.AddDays(-rng.Next(1, 12)).AddHours(-rng.Next(0, 10));

                _context.CreditTopUpOrders.Add(new CreditTopUpOrder
                {
                    ParentId = parentUser.Id,
                    ReferenceCode = refCode,
                    Amount = topUpAmount,
                    PaymentProvider = provider,
                    Status = "Completed",
                    IsDevValidated = true,
                    CreatedAt = topUpTime,
                    CompletedAt = topUpTime
                });
                _context.CreditTransactions.Add(new CreditTransaction
                {
                    ParentId = parentUser.Id,
                    Amount = topUpAmount,
                    Type = "Added",
                    CreatedAt = topUpTime,
                    Description = $"Recharge de crédits via {provider} (Validation DEV · {refCode})"
                });
                createdTopUps++;

                await _context.SaveChangesAsync();

                int numChildren = rng.Next(3) == 0 ? 2 : 1;
                var usedChildNames = new HashSet<string>();

                for (int c = 0; c < numChildren; c++)
                {
                    var availableNames = ChildFirstNames.Where(n => !usedChildNames.Contains(n)).ToList();
                    var cFirst = availableNames[rng.Next(availableNames.Count)];
                    usedChildNames.Add(cFirst);

                    var child = new Child
                    {
                        ParentId = parentUser.Id,
                        SchoolId = school.Id,
                        FirstName = cFirst,
                        LastName = pLast,
                        ClassNumber = Classes[rng.Next(Classes.Length)],
                        FoodPreferences = FoodPreferences[rng.Next(FoodPreferences.Length)]
                    };
                    _context.Children.Add(child);
                    await _context.SaveChangesAsync();
                    createdChildren++;

                    if (allergies.Any() && rng.NextDouble() < 0.45)
                    {
                        int allergyCount = rng.Next(3) == 0 ? 2 : 1;
                        foreach (var allergy in allergies.OrderBy(_ => rng.Next()).Take(allergyCount))
                        {
                            _context.ChildAllergies.Add(new ChildAllergy
                            {
                                ChildId = child.Id,
                                AllergyId = allergy.Id
                            });
                        }
                    }

                    var chosenDays = openMenus
                        .Where(m => (m.Menu.MenuDate == today && rng.NextDouble() < 0.70) ||
                                    (m.Menu.MenuDate != today && rng.NextDouble() < 0.35))
                        .Take(8)
                        .ToList();

                    foreach (var (menu, choices) in chosenDays)
                    {
                        var meal = choices[rng.Next(choices.Count)];
                        bool extra = rng.NextDouble() < 0.25;
                        decimal total = meal.Price + (extra ? 1.50m : 0.00m);
                        bool isCancelled = menu.MenuDate != today && rng.NextDouble() < 0.12;
                        var orderTime = nowUtc.AddDays(-rng.Next(0, 6));

                        var order = new Order
                        {
                            ChildId = child.Id,
                            MealId = meal.Id,
                            DailyMenuId = menu.Id,
                            OrderDate = menu.MenuDate,
                            HasExtraPortion = extra,
                            TotalPrice = total,
                            Status = isCancelled ? "Cancelled" : "Active",
                            CreatedAt = orderTime,
                            CancelledAt = isCancelled ? nowUtc : null
                        };
                        _context.Orders.Add(order);
                        await _context.SaveChangesAsync();
                        createdOrders++;

                        if (balance >= total)
                        {
                            balance -= total;
                            _context.CreditTransactions.Add(new CreditTransaction
                            {
                                ParentId = parentUser.Id,
                                OrderId = order.Id,
                                Amount = total,
                                Type = "Used",
                                CreatedAt = orderTime,
                                Description = $"Paiement du repas {meal.Name} ({total:C2})"
                            });

                            if (isCancelled)
                            {
                                balance += total;
                                _context.CreditTransactions.Add(new CreditTransaction
                                {
                                    ParentId = parentUser.Id,
                                    OrderId = order.Id,
                                    Amount = total,
                                    Type = "Added",
                                    CreatedAt = nowUtc,
                                    Description = $"Remboursement pour annulation du repas {meal.Name} du {menu.MenuDate:dd/MM/yyyy}"
                                });
                            }
                        }
                    }
                }

                parentUser.CreditBalance = balance;
                await _context.SaveChangesAsync();
            }
        }

        await transaction.CommitAsync();

        return (true,
            $"Données aléatoires générées sur {selectedSchools.Count} école(s) : " +
            $"{createdAdmins} directeur(s), {createdParents} parent(s), {createdChildren} élève(s), " +
            $"{createdMenus} menu(s), {createdOrders} commande(s) et {createdTopUps} recharge(s).");
    }

    private static ApplicationUser CreateUserEntity(
        string fullName,
        string email,
        string passwordHash,
        int schoolId,
        decimal creditBalance)
    {
        var normalized = email.ToUpperInvariant();
        return new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            FullName = fullName,
            UserName = email,
            NormalizedUserName = normalized,
            Email = email,
            NormalizedEmail = normalized,
            EmailConfirmed = true,
            PasswordHash = passwordHash,
            SecurityStamp = Guid.NewGuid().ToString("N").ToUpperInvariant(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            LockoutEnabled = true,
            SchoolId = schoolId,
            CreditBalance = creditBalance
        };
    }

    private static string GenerateUniqueEmail(
        string first,
        string last,
        string domain,
        HashSet<string> existingEmails,
        Random rng)
    {
        string f = StripAccents(first);
        string l = StripAccents(last);
        while (true)
        {
            int num = rng.Next(100, 9999);
            string candidate = $"{f}.{l}.{num}@{domain}";
            if (existingEmails.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private static string StripAccents(string input)
    {
        var normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }
}
