using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;

namespace SmartLunch.Services;

public interface IOrderService
{
    Task<ParentCalendarViewModel?> BuildParentCalendarAsync(string parentId, int? childId, int? month, int? year);
    Task<(bool Success, string Message)> SubmitBatchOrdersAsync(string parentId, BatchOrderSubmissionModel model);
    Task<(bool Found, string Message)> ToggleFavoriteAsync(string parentId, int childId, int mealId);
    Task<ParentOrdersViewModel> GetParentOrdersAsync(string parentId, int? childId);
    Task<(bool Success, string Message)> CancelOrderAsync(string parentId, int orderId);
    Task<ParentCreditsViewModel?> GetParentCreditsAsync(string parentId);
    Task<(bool Success, string Message)> TopUpWithInteracAsync(string parentId, InteracTopUpViewModel model);
    Task<AdminDailyReportViewModel> GetDailyReportAsync(int schoolId, DateOnly date);
    Task<EmergencyCancelViewModel> BuildEmergencyCancelAsync(int schoolId, DateOnly date);
    Task<(int CancelledCount, decimal TotalRefunded)> EmergencyCancelDayAsync(int schoolId, DateOnly date, string reason);
}

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _context;
    private const decimal ExtraPortionPrice = 1.50m;
    private static readonly TimeSpan CutoffTime = new(8, 30, 0);

    public OrderService(ApplicationDbContext context)
    {
        _context = context;
    }

    // Heure limite : 08 h 30 le jour même
    private static bool IsCutoffPassed(DateOnly date)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (date < today) return true;
        if (date == today && DateTime.Now.TimeOfDay >= CutoffTime) return true;
        return false;
    }

    private static bool HasAllergyConflict(string ingredientsAndAllergens, string allergyName)
    {
        if (string.IsNullOrWhiteSpace(ingredientsAndAllergens) || string.IsNullOrWhiteSpace(allergyName))
            return false;

        var a = allergyName.Trim().ToLowerInvariant();
        var text = ingredientsAndAllergens.ToLowerInvariant();

        if (text.Contains(a)) return true;
        if (a.Contains("arachide") && text.Contains("arachide")) return true;
        if (a.Contains("laitier") && (text.Contains("lait") || text.Contains("fromage") || text.Contains("beurre") || text.Contains("crème"))) return true;
        if (a.Contains("gluten") && (text.Contains("gluten") || text.Contains("blé") || text.Contains("farine"))) return true;
        if ((a.Contains("œuf") || a.Contains("oeuf")) && (text.Contains("œuf") || text.Contains("oeuf"))) return true;
        if (a.Contains("soja") && text.Contains("soja")) return true;
        if (a.Contains("mer") && (text.Contains("poisson") || text.Contains("fruits de mer") || text.Contains("crevette"))) return true;
        if (a.Contains("noix") && text.Contains("noix")) return true;
        if (a.Contains("moutarde") && text.Contains("moutarde")) return true;

        return false;
    }

    public async Task<ParentCalendarViewModel?> BuildParentCalendarAsync(string parentId, int? childId, int? month, int? year)
    {
        var children = await _context.Children
            .AsNoTracking()
            .Where(c => c.ParentId == parentId)
            .Include(c => c.School)
            .Include(c => c.ChildAllergies)
                .ThenInclude(ca => ca.Allergy)
            .OrderBy(c => c.FirstName)
            .ToListAsync();

        if (!children.Any()) return null;

        var parentInfo = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == parentId)
            .Select(u => new
            {
                u.CreditBalance,
                u.SchoolId,
                SchoolName = u.School != null ? u.School.Name : null,
                SchoolCity = u.School != null ? u.School.City : null
            })
            .FirstOrDefaultAsync();

        var parentBalance = parentInfo?.CreditBalance ?? 0.00m;

        var selectedChild = children.FirstOrDefault(c => c.Id == childId) ?? children.First();
        var targetSchoolId = selectedChild.SchoolId ?? parentInfo?.SchoolId;
        var selectedSchoolName = selectedChild.School?.Name ?? parentInfo?.SchoolName;
        var selectedSchoolCity = selectedChild.School?.City ?? parentInfo?.SchoolCity;

        var childAllergies = selectedChild.ChildAllergies
            .Select(ca => ca.Allergy.Name)
            .OrderBy(name => name)
            .ToList();

        var today = DateTime.Today;
        int targetMonth = month ?? today.Month;
        int targetYear = year ?? today.Year;

        var favoriteMealIds = await _context.FavoriteMeals
            .AsNoTracking()
            .Where(fm => fm.ChildId == selectedChild.Id)
            .Select(fm => fm.MealId)
            .ToHashSetAsync();

        var dailyMenus = targetSchoolId.HasValue
            ? await _context.DailyMenus
                .AsNoTracking()
                .Where(dm => dm.SchoolId == targetSchoolId.Value && dm.MenuDate.Year == targetYear && dm.MenuDate.Month == targetMonth)
                .Include(dm => dm.DailyMenuMeals)
                    .ThenInclude(dmm => dmm.Meal)
                .OrderBy(dm => dm.MenuDate)
                .ToListAsync()
            : new List<DailyMenu>();

        var existingOrders = await _context.Orders
            .AsNoTracking()
            .Where(o => o.ChildId == selectedChild.Id &&
                        o.OrderDate.Year == targetYear &&
                        o.OrderDate.Month == targetMonth &&
                        o.Status == "Active")
            .Include(o => o.Meal)
            .ToDictionaryAsync(o => o.DailyMenuId);

        var daysList = new List<CalendarDayItemViewModel>();
        foreach (var dm in dailyMenus)
        {
            existingOrders.TryGetValue(dm.Id, out var existingOrder);
            bool cutoffPassed = IsCutoffPassed(dm.MenuDate);

            daysList.Add(new CalendarDayItemViewModel
            {
                Date = dm.MenuDate,
                DailyMenuId = dm.Id,
                IsClosed = dm.IsClosed,
                IsCutoffPassed = cutoffPassed,
                CanCancelOrModify = !cutoffPassed,
                ExistingOrder = existingOrder,
                Meals = dm.DailyMenuMeals.Select(dmm =>
                {
                    var meal = dmm.Meal;
                    var conflicts = childAllergies
                        .Where(a => HasAllergyConflict(meal.IngredientsAndAllergens, a))
                        .ToList();

                    return new CalendarMealItemViewModel
                    {
                        MealId = meal.Id,
                        Name = meal.Name,
                        Price = meal.Price,
                        IsPopular = meal.IsPopular,
                        IsFavorite = favoriteMealIds.Contains(meal.Id),
                        HasAllergyConflict = conflicts.Any(),
                        ConflictingAllergies = conflicts
                    };
                }).ToList()
            });
        }

        // Regroupement par semaine scolaire (lundi au vendredi)
        var weeks = new List<List<CalendarDayItemViewModel>>();
        var currentWeek = new List<CalendarDayItemViewModel>();

        foreach (var day in daysList)
        {
            if (day.Date.DayOfWeek == DayOfWeek.Monday && currentWeek.Any())
            {
                weeks.Add(currentWeek);
                currentWeek = new List<CalendarDayItemViewModel>();
            }
            currentWeek.Add(day);
        }
        if (currentWeek.Any()) weeks.Add(currentWeek);

        var culture = new CultureInfo("fr-CA");
        return new ParentCalendarViewModel
        {
            SelectedChildId = selectedChild.Id,
            SelectedChild = selectedChild,
            Children = children,
            ChildAllergies = childAllergies,
            Month = targetMonth,
            Year = targetYear,
            MonthName = culture.DateTimeFormat.GetMonthName(targetMonth),
            ParentBalance = parentBalance,
            SelectedSchoolName = selectedSchoolName,
            SelectedSchoolCity = selectedSchoolCity,
            Weeks = weeks
        };
    }

    public async Task<(bool Success, string Message)> SubmitBatchOrdersAsync(string parentId, BatchOrderSubmissionModel model)
    {
        var child = await _context.Children
            .AsNoTracking()
            .Where(c => c.Id == model.ChildId && c.ParentId == parentId)
            .Select(c => new { c.Id, c.SchoolId })
            .FirstOrDefaultAsync();

        if (child == null)
        {
            return (false, "Action non autorisée sur cet enfant.");
        }

        var validSelections = model.Selections?
            .Where(s => s.MealId > 0 && s.DailyMenuId > 0)
            .GroupBy(s => s.DailyMenuId)
            .Select(g => g.First())
            .ToList() ?? new List<DayOrderSelection>();

        if (!validSelections.Any())
        {
            return (false, "Veuillez sélectionner au moins un repas à commander.");
        }

        var parent = await _context.Users.FirstOrDefaultAsync(u => u.Id == parentId);
        if (parent == null)
        {
            return (false, "Compte parent introuvable.");
        }

        var expectedSchoolId = child.SchoolId ?? parent.SchoolId;

        var requestedMenuIds = validSelections.Select(s => s.DailyMenuId).ToList();

        var menusQuery = _context.DailyMenus
            .AsNoTracking()
            .Where(dm => requestedMenuIds.Contains(dm.Id));

        if (expectedSchoolId.HasValue)
        {
            menusQuery = menusQuery.Where(dm => dm.SchoolId == expectedSchoolId.Value);
        }

        var menusById = await menusQuery
            .Include(dm => dm.DailyMenuMeals)
                .ThenInclude(dmm => dmm.Meal)
            .ToDictionaryAsync(dm => dm.Id);

        var existingActiveMenuIds = await _context.Orders
            .AsNoTracking()
            .Where(o => o.ChildId == model.ChildId &&
                        requestedMenuIds.Contains(o.DailyMenuId) &&
                        o.Status == "Active")
            .Select(o => o.DailyMenuId)
            .ToHashSetAsync();

        decimal grandTotal = 0.00m;
        var ordersToSave = new List<Order>();

        foreach (var sel in validSelections)
        {
            if (!menusById.TryGetValue(sel.DailyMenuId, out var dailyMenu)) continue;
            if (dailyMenu.IsClosed || IsCutoffPassed(dailyMenu.MenuDate)) continue;

            if (existingActiveMenuIds.Contains(sel.DailyMenuId)) continue;

            var meal = dailyMenu.DailyMenuMeals
                .FirstOrDefault(dmm => dmm.MealId == sel.MealId)?.Meal;
            if (meal == null) continue;

            decimal price = meal.Price + (sel.HasExtraPortion ? ExtraPortionPrice : 0.00m);
            grandTotal += price;

            ordersToSave.Add(new Order
            {
                ChildId = model.ChildId,
                MealId = meal.Id,
                DailyMenuId = dailyMenu.Id,
                OrderDate = dailyMenu.MenuDate,
                HasExtraPortion = sel.HasExtraPortion,
                TotalPrice = price,
                Status = "Active",
                CreatedAt = DateTime.UtcNow
            });
        }

        if (!ordersToSave.Any())
        {
            return (false, "Aucune nouvelle commande n'a pu être enregistrée (journées fermées, échues ou déjà commandées).");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        _context.Orders.AddRange(ordersToSave);
        await _context.SaveChangesAsync();

        if (model.UseCredits && parent.CreditBalance > 0)
        {
            decimal creditUsed = Math.Min(parent.CreditBalance, grandTotal);
            parent.CreditBalance -= creditUsed;

            _context.CreditTransactions.Add(new CreditTransaction
            {
                ParentId = parent.Id,
                OrderId = ordersToSave.Count == 1 ? ordersToSave[0].Id : null,
                Amount = creditUsed,
                Type = "Used",
                CreatedAt = DateTime.UtcNow,
                Description = $"Paiement de {ordersToSave.Count} repas commandé(s) ({grandTotal:C2})"
            });
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        return (true, $"{ordersToSave.Count} repas commandé(s) avec succès pour un montant total de {grandTotal:C2}.");
    }

    public async Task<(bool Found, string Message)> ToggleFavoriteAsync(string parentId, int childId, int mealId)
    {
        bool ownsChild = await _context.Children
            .AsNoTracking()
            .AnyAsync(c => c.Id == childId && c.ParentId == parentId);

        if (!ownsChild) return (false, string.Empty);

        var existing = await _context.FavoriteMeals
            .FirstOrDefaultAsync(fm => fm.ChildId == childId && fm.MealId == mealId);

        if (existing != null)
        {
            _context.FavoriteMeals.Remove(existing);
            await _context.SaveChangesAsync();
            return (true, "Repas retiré des favoris.");
        }

        _context.FavoriteMeals.Add(new FavoriteMeal { ChildId = childId, MealId = mealId });
        await _context.SaveChangesAsync();
        return (true, "Repas ajouté aux favoris.");
    }

    public async Task<ParentOrdersViewModel> GetParentOrdersAsync(string parentId, int? childId)
    {
        var children = await _context.Children
            .AsNoTracking()
            .Where(c => c.ParentId == parentId)
            .OrderBy(c => c.FirstName)
            .ToListAsync();

        var query = _context.Orders
            .AsNoTracking()
            .Where(o => o.Child.ParentId == parentId);

        if (childId.HasValue)
        {
            query = query.Where(o => o.ChildId == childId.Value);
        }

        var rawOrders = await query
            .OrderByDescending(o => o.OrderDate)
            .Select(o => new
            {
                o.Id,
                o.OrderDate,
                ChildFullName = o.Child.FirstName + " " + o.Child.LastName,
                o.Child.ClassNumber,
                MealName = o.Meal.Name,
                o.HasExtraPortion,
                o.TotalPrice,
                o.Status
            })
            .ToListAsync();

        return new ParentOrdersViewModel
        {
            Children = children,
            SelectedChildId = childId,
            Orders = rawOrders.Select(o => new ParentOrderItemViewModel
            {
                Id = o.Id,
                OrderDate = o.OrderDate,
                ChildFullName = o.ChildFullName,
                ClassNumber = o.ClassNumber,
                MealName = o.MealName,
                HasExtraPortion = o.HasExtraPortion,
                TotalPrice = o.TotalPrice,
                Status = o.Status,
                CanCancel = o.Status == "Active" && !IsCutoffPassed(o.OrderDate)
            }).ToList()
        };
    }

    public async Task<(bool Success, string Message)> CancelOrderAsync(string parentId, int orderId)
    {
        var order = await _context.Orders
            .Include(o => o.Meal)
            .Include(o => o.Child)
                .ThenInclude(c => c.Parent)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.Child.ParentId == parentId);

        if (order == null)
        {
            return (false, "Commande introuvable.");
        }

        if (order.Status != "Active")
        {
            return (false, "Cette commande est déjà annulée.");
        }

        if (IsCutoffPassed(order.OrderDate))
        {
            return (false, "L'annulation n'est plus autorisée après 08 h 30 le jour du repas.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        order.Status = "Cancelled";
        order.CancelledAt = DateTime.UtcNow;

        var parent = order.Child.Parent;
        parent.CreditBalance += order.TotalPrice;

        _context.CreditTransactions.Add(new CreditTransaction
        {
            ParentId = parent.Id,
            OrderId = order.Id,
            Amount = order.TotalPrice,
            Type = "Added",
            CreatedAt = DateTime.UtcNow,
            Description = $"Remboursement pour annulation du repas {order.Meal.Name} du {order.OrderDate:dd/MM/yyyy}"
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Commande annulée avec succès. Un crédit de {order.TotalPrice:C2} a été ajouté à votre compte.");
    }

    // Numéro de carte virtuelle déterministe dérivé de l'identifiant
    private static string BuildVirtualCardNumber(string userId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(userId));
        var lastFour = (BitConverter.ToUInt16(hash, 0) % 10000).ToString("D4");
        return $"6042 •••• •••• {lastFour}";
    }

    public async Task<ParentCreditsViewModel?> GetParentCreditsAsync(string parentId)
    {
        var parent = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == parentId)
            .Select(u => new { u.CreditBalance, u.FullName, u.Email })
            .FirstOrDefaultAsync();

        if (parent == null) return null;

        var transactions = await _context.CreditTransactions
            .AsNoTracking()
            .Where(ct => ct.ParentId == parentId)
            .OrderByDescending(ct => ct.CreatedAt)
            .ToListAsync();

        var email = parent.Email ?? string.Empty;
        return new ParentCreditsViewModel
        {
            Balance = parent.CreditBalance,
            CardholderName = string.IsNullOrWhiteSpace(parent.FullName) ? email : parent.FullName,
            CardNumber = BuildVirtualCardNumber(parentId),
            UserEmail = email,
            InteracTopUp = new InteracTopUpViewModel { InteracEmail = email },
            Transactions = transactions
        };
    }

    public async Task<(bool Success, string Message)> TopUpWithInteracAsync(string parentId, InteracTopUpViewModel model)
    {
        var amount = Math.Round(model.Amount, 2);
        if (amount < 1.00m || amount > 500.00m)
        {
            return (false, "Le montant du virement Interac doit être compris entre 1,00 $ et 500,00 $.");
        }

        var parent = await _context.Users.FirstOrDefaultAsync(u => u.Id == parentId);
        if (parent == null)
        {
            return (false, "Compte introuvable.");
        }

        var reference = $"INT-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(4)}";
        var senderEmail = model.InteracEmail.Trim().ToLowerInvariant();
        var note = string.IsNullOrWhiteSpace(model.Note) ? string.Empty : $" — {model.Note.Trim()}";

        await using var transaction = await _context.Database.BeginTransactionAsync();

        parent.CreditBalance += amount;
        _context.CreditTransactions.Add(new CreditTransaction
        {
            ParentId = parent.Id,
            Amount = amount,
            Type = "Added",
            CreatedAt = DateTime.UtcNow,
            Description = $"Virement Interac (réf. {reference}) depuis {senderEmail}{note}"
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Virement Interac simulé accepté (réf. {reference}). {amount:C2} ont été ajoutés à votre carte virtuelle.");
    }

    public async Task<AdminDailyReportViewModel> GetDailyReportAsync(int schoolId, DateOnly date)
    {
        var school = await _context.Schools
            .AsNoTracking()
            .Where(s => s.Id == schoolId)
            .Select(s => new { s.Name, s.City })
            .FirstOrDefaultAsync();

        var orders = await _context.Orders
            .AsNoTracking()
            .Where(o => o.DailyMenu.SchoolId == schoolId && o.OrderDate == date && o.Status == "Active")
            .Include(o => o.Child)
            .Include(o => o.Meal)
            .OrderBy(o => o.Child.ClassNumber)
                .ThenBy(o => o.Child.LastName)
            .ToListAsync();

        var mealCounts = orders
            .GroupBy(o => o.Meal.Name)
            .ToDictionary(g => g.Key, g => g.Count());

        return new AdminDailyReportViewModel
        {
            SchoolId = schoolId,
            SchoolName = school?.Name ?? "École",
            SchoolCity = school?.City ?? string.Empty,
            SelectedDate = date,
            Orders = orders,
            MealCounts = mealCounts,
            TotalOrders = orders.Count,
            TotalExtraPortions = orders.Count(o => o.HasExtraPortion)
        };
    }

    public async Task<EmergencyCancelViewModel> BuildEmergencyCancelAsync(int schoolId, DateOnly date)
    {
        var schoolName = await _context.Schools
            .AsNoTracking()
            .Where(s => s.Id == schoolId)
            .Select(s => s.Name)
            .FirstOrDefaultAsync() ?? "École";

        var isClosed = await _context.DailyMenus
            .AsNoTracking()
            .Where(dm => dm.SchoolId == schoolId && dm.MenuDate == date)
            .Select(dm => dm.IsClosed)
            .FirstOrDefaultAsync();

        var activePrices = await _context.Orders
            .AsNoTracking()
            .Where(o => o.DailyMenu.SchoolId == schoolId && o.OrderDate == date && o.Status == "Active")
            .Select(o => o.TotalPrice)
            .ToListAsync();

        return new EmergencyCancelViewModel
        {
            SchoolId = schoolId,
            SchoolName = schoolName,
            Date = date,
            AffectedOrdersCount = activePrices.Count,
            TotalRefundAmount = activePrices.Sum(),
            IsAlreadyClosed = isClosed
        };
    }

    public async Task<(int CancelledCount, decimal TotalRefunded)> EmergencyCancelDayAsync(int schoolId, DateOnly date, string reason)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var activeOrders = await _context.Orders
            .Where(o => o.DailyMenu.SchoolId == schoolId && o.OrderDate == date && o.Status == "Active")
            .Include(o => o.Child)
                .ThenInclude(c => c.Parent)
            .Include(o => o.Meal)
            .ToListAsync();

        var dailyMenu = await _context.DailyMenus
            .FirstOrDefaultAsync(dm => dm.SchoolId == schoolId && dm.MenuDate == date);

        if (dailyMenu == null)
        {
            _context.DailyMenus.Add(new DailyMenu { SchoolId = schoolId, MenuDate = date, IsClosed = true });
        }
        else
        {
            dailyMenu.IsClosed = true;
        }

        int refundCount = 0;
        decimal totalRefunded = 0.00m;

        foreach (var order in activeOrders)
        {
            order.Status = "Cancelled";
            order.CancelledAt = DateTime.UtcNow;

            var parent = order.Child.Parent;
            if (parent != null)
            {
                parent.CreditBalance += order.TotalPrice;
                totalRefunded += order.TotalPrice;
                refundCount++;

                _context.CreditTransactions.Add(new CreditTransaction
                {
                    ParentId = parent.Id,
                    OrderId = order.Id,
                    Amount = order.TotalPrice,
                    Type = "Added",
                    CreatedAt = DateTime.UtcNow,
                    Description = $"Fermeture exceptionnelle ({reason}) - Remboursement pour {order.Child.FirstName} ({order.Meal.Name})"
                });
            }
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (refundCount, totalRefunded);
    }
}
