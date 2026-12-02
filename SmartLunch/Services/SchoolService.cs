using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Data;
using SmartLunch.Models;
using SmartLunch.Models.ViewModels;

namespace SmartLunch.Services;

public interface ISchoolService
{
    Task<List<SchoolLookupDto>> SearchActiveSchoolsAsync(string? query, string? city = null, string? sector = null, int limit = 40);
    Task<List<SchoolLookupDto>> GetSchoolsWithActivityFirstAsync(int limit = 25);
    Task<List<string>> GetDistinctCitiesAsync();
    Task<List<string>> GetDistinctSchoolBoardsAsync();
    Task<School?> GetSchoolByIdAsync(int id);
    Task<int?> GetDefaultSchoolIdAsync();

    Task<SchoolDirectoryViewModel> GetDirectoryAsync(
        string? search,
        string? city,
        string? board,
        string? sector,
        int page = 1,
        int pageSize = 25);

    Task<(bool Success, string Message, School? School)> CreateSchoolAsync(SchoolFormViewModel model);
    Task<(bool Success, string Message)> UpdateSchoolAsync(int id, SchoolFormViewModel model);
    Task<(bool Success, string Message)> ToggleActiveAsync(int id);
}

public class SchoolService : ISchoolService
{
    private readonly ApplicationDbContext _context;

    public SchoolService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<SchoolLookupDto>> SearchActiveSchoolsAsync(
        string? query,
        string? city = null,
        string? sector = null,
        int limit = 40)
    {
        var baseQuery = _context.Schools
            .AsNoTracking()
            .Where(s => s.IsActive);

        if (!string.IsNullOrWhiteSpace(city))
        {
            var trimmedCity = city.Trim();
            baseQuery = baseQuery.Where(s => s.City == trimmedCity);
        }

        if (!string.IsNullOrWhiteSpace(sector))
        {
            var trimmedSector = sector.Trim();
            baseQuery = baseQuery.Where(s => s.Sector == trimmedSector);
        }

        var allMatching = await baseQuery
            .OrderBy(s => s.City)
            .ThenBy(s => s.Name)
            .Select(s => new SchoolLookupDto
            {
                Id = s.Id,
                Name = s.Name,
                SchoolBoard = s.SchoolBoard,
                Sector = s.Sector,
                City = s.City,
                Address = s.Address,
                PostalCode = s.PostalCode
            })
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var tokens = NormalizeSearch(query)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            allMatching = allMatching
                .Where(s =>
                {
                    var haystack = NormalizeSearch($"{s.Name} {s.City} {s.SchoolBoard} {s.Address} {s.PostalCode}");
                    return tokens.All(t => haystack.Contains(t, StringComparison.Ordinal));
                })
                .ToList();
        }

        return allMatching.Take(Math.Clamp(limit, 1, 100)).ToList();
    }

    public async Task<List<SchoolLookupDto>> GetSchoolsWithActivityFirstAsync(int limit = 25)
    {
        return await _context.Schools
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderByDescending(s => s.DailyMenus.Count > 0 || s.Users.Count > 0)
            .ThenByDescending(s => s.Users.Count)
            .ThenBy(s => s.City)
            .ThenBy(s => s.Name)
            .Take(limit)
            .Select(s => new SchoolLookupDto
            {
                Id = s.Id,
                Name = s.Name,
                SchoolBoard = s.SchoolBoard,
                Sector = s.Sector,
                City = s.City,
                Address = s.Address,
                PostalCode = s.PostalCode
            })
            .ToListAsync();
    }

    public async Task<List<string>> GetDistinctCitiesAsync()
    {
        return await _context.Schools
            .AsNoTracking()
            .Where(s => s.IsActive && s.City != "")
            .Select(s => s.City)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync();
    }

    public async Task<List<string>> GetDistinctSchoolBoardsAsync()
    {
        return await _context.Schools
            .AsNoTracking()
            .Where(s => s.SchoolBoard != "")
            .Select(s => s.SchoolBoard)
            .Distinct()
            .OrderBy(b => b)
            .ToListAsync();
    }

    public async Task<School?> GetSchoolByIdAsync(int id)
    {
        return await _context.Schools
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<int?> GetDefaultSchoolIdAsync()
    {
        var withMenus = await _context.Schools
            .AsNoTracking()
            .Where(s => s.IsActive && s.DailyMenus.Any())
            .OrderBy(s => s.Id)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();

        if (withMenus.HasValue) return withMenus;

        return await _context.Schools
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Id)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();
    }

    public async Task<SchoolDirectoryViewModel> GetDirectoryAsync(
        string? search,
        string? city,
        string? board,
        string? sector,
        int page = 1,
        int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 100);

        var adminRoleId = await _context.Roles
            .AsNoTracking()
            .Where(r => r.Name == "Administrator")
            .Select(r => r.Id)
            .FirstOrDefaultAsync();

        var parentRoleId = await _context.Roles
            .AsNoTracking()
            .Where(r => r.Name == "Parent")
            .Select(r => r.Id)
            .FirstOrDefaultAsync();

        var query = _context.Schools.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(city))
        {
            var c = city.Trim();
            query = query.Where(s => s.City == c);
        }

        if (!string.IsNullOrWhiteSpace(board))
        {
            var b = board.Trim();
            query = query.Where(s => s.SchoolBoard == b);
        }

        if (!string.IsNullOrWhiteSpace(sector))
        {
            var sec = sector.Trim();
            query = query.Where(s => s.Sector == sec);
        }

        var rawSchools = await query
            .OrderByDescending(s => s.DailyMenus.Count > 0 || s.Users.Count > 0)
            .ThenBy(s => s.City)
            .ThenBy(s => s.Name)
            .Select(s => new SchoolListItemViewModel
            {
                Id = s.Id,
                MeqCode = s.MeqCode,
                Name = s.Name,
                SchoolBoard = s.SchoolBoard,
                Sector = s.Sector,
                City = s.City,
                Address = s.Address,
                PostalCode = s.PostalCode,
                IsActive = s.IsActive,
                ChildrenCount = s.Children.Count,
                PlannedMenusCount = s.DailyMenus.Count
            })
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var tokens = NormalizeSearch(search)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            rawSchools = rawSchools
                .Where(s =>
                {
                    var haystack = NormalizeSearch($"{s.Name} {s.City} {s.SchoolBoard} {s.Address} {s.PostalCode} {s.MeqCode}");
                    return tokens.All(t => haystack.Contains(t, StringComparison.Ordinal));
                })
                .ToList();
        }

        int totalCount = rawSchools.Count;
        int totalActiveCount = rawSchools.Count(s => s.IsActive);

        var paged = rawSchools
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        // Compte des admins et parents par école pour la page courante (requête unique)
        var pageSchoolIds = paged.Select(s => s.Id).ToList();
        if (pageSchoolIds.Any())
        {
            var userRoleCounts = await (
                from u in _context.Users.AsNoTracking()
                join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                where u.SchoolId.HasValue && pageSchoolIds.Contains(u.SchoolId.Value)
                group ur by new { SchoolId = u.SchoolId!.Value, ur.RoleId } into g
                select new { g.Key.SchoolId, g.Key.RoleId, Count = g.Count() }
            ).ToListAsync();

            foreach (var item in paged)
            {
                item.AdminsCount = userRoleCounts
                    .Where(x => x.SchoolId == item.Id && x.RoleId == adminRoleId)
                    .Sum(x => x.Count);
                item.ParentsCount = userRoleCounts
                    .Where(x => x.SchoolId == item.Id && x.RoleId == parentRoleId)
                    .Sum(x => x.Count);
            }
        }

        return new SchoolDirectoryViewModel
        {
            Search = search,
            SelectedCity = city,
            SelectedBoard = board,
            SelectedSector = sector,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalActiveCount = totalActiveCount,
            Cities = await GetDistinctCitiesAsync(),
            SchoolBoards = await GetDistinctSchoolBoardsAsync(),
            Schools = paged
        };
    }

    public async Task<(bool Success, string Message, School? School)> CreateSchoolAsync(SchoolFormViewModel model)
    {
        var name = model.Name.Trim();
        var city = model.City.Trim();

        bool duplicate = await _context.Schools
            .AsNoTracking()
            .AnyAsync(s => s.Name.ToLower() == name.ToLower() && s.City.ToLower() == city.ToLower());

        if (duplicate)
        {
            return (false, $"Une école nommée « {name} » existe déjà à {city}.", null);
        }

        var school = new School
        {
            MeqCode = model.MeqCode?.Trim() ?? string.Empty,
            Name = name,
            SchoolBoard = string.IsNullOrWhiteSpace(model.SchoolBoard)
                ? (model.Sector == "Privé" ? "Établissement privé" : "Réseau scolaire du Grand Montréal")
                : model.SchoolBoard.Trim(),
            Sector = model.Sector == "Privé" ? "Privé" : "Public",
            City = city,
            Address = model.Address?.Trim() ?? string.Empty,
            PostalCode = model.PostalCode?.Trim().ToUpperInvariant() ?? string.Empty,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.Schools.Add(school);
        await _context.SaveChangesAsync();

        return (true, $"L'école « {school.Name} » ({school.City}) a été ajoutée avec succès.", school);
    }

    public async Task<(bool Success, string Message)> UpdateSchoolAsync(int id, SchoolFormViewModel model)
    {
        var school = await _context.Schools.FirstOrDefaultAsync(s => s.Id == id);
        if (school == null)
        {
            return (false, "École introuvable.");
        }

        school.Name = model.Name.Trim();
        school.SchoolBoard = string.IsNullOrWhiteSpace(model.SchoolBoard)
            ? (model.Sector == "Privé" ? "Établissement privé" : "Réseau scolaire du Grand Montréal")
            : model.SchoolBoard.Trim();
        school.Sector = model.Sector == "Privé" ? "Privé" : "Public";
        school.City = model.City.Trim();
        school.Address = model.Address?.Trim() ?? string.Empty;
        school.PostalCode = model.PostalCode?.Trim().ToUpperInvariant() ?? string.Empty;
        school.MeqCode = model.MeqCode?.Trim() ?? string.Empty;
        school.IsActive = model.IsActive;

        await _context.SaveChangesAsync();
        return (true, $"Les informations de « {school.Name} » ont été mises à jour.");
    }

    public async Task<(bool Success, string Message)> ToggleActiveAsync(int id)
    {
        var school = await _context.Schools.FirstOrDefaultAsync(s => s.Id == id);
        if (school == null)
        {
            return (false, "École introuvable.");
        }

        school.IsActive = !school.IsActive;
        await _context.SaveChangesAsync();

        return (true, school.IsActive
            ? $"L'école « {school.Name} » est maintenant active."
            : $"L'école « {school.Name} » a été désactivée.");
    }

    private static string NormalizeSearch(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
