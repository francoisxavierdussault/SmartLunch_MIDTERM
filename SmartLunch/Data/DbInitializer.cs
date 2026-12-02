using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Models;

namespace SmartLunch.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        await context.Database.EnsureCreatedAsync();

        // Assure la création de la table CreditTopUpOrders sur une base SQLite existante
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "CreditTopUpOrders" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CreditTopUpOrders" PRIMARY KEY AUTOINCREMENT,
                "ParentId" TEXT NOT NULL,
                "ReferenceCode" TEXT NOT NULL,
                "Amount" TEXT NOT NULL,
                "PaymentProvider" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "IsDevValidated" INTEGER NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "CompletedAt" TEXT NULL,
                CONSTRAINT "FK_CreditTopUpOrders_AspNetUsers_ParentId" FOREIGN KEY ("ParentId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CreditTopUpOrders_ReferenceCode" ON "CreditTopUpOrders" ("ReferenceCode");
            CREATE INDEX IF NOT EXISTS "IX_CreditTopUpOrders_ParentId" ON "CreditTopUpOrders" ("ParentId");
            """);

        // Rôles
        string[] roles = ["Administrator", "Parent"];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // Comptes par défaut
        const string adminEmail = "admin@smartlunch.com";
        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Directrice Salima",
                EmailConfirmed = true,
                CreditBalance = 0.00m
            };
            var result = await userManager.CreateAsync(adminUser, "Admin123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, "Administrator");
            }
        }

        const string parentEmail = "parent@smartlunch.com";
        var parentUser = await userManager.FindByEmailAsync(parentEmail);
        if (parentUser == null)
        {
            parentUser = new ApplicationUser
            {
                UserName = parentEmail,
                Email = parentEmail,
                FullName = "Jean Tremblay",
                EmailConfirmed = true,
                CreditBalance = 25.00m
            };
            var result = await userManager.CreateAsync(parentUser, "Parent123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(parentUser, "Parent");

                context.CreditTransactions.Add(new CreditTransaction
                {
                    ParentId = parentUser.Id,
                    Amount = 25.00m,
                    Type = "Added",
                    CreatedAt = DateTime.UtcNow.AddDays(-10),
                    Description = "Solde initial de demonstration"
                });
                await context.SaveChangesAsync();
            }
        }

        const string parent2Email = "marie.dubois@exemple.com";
        var parent2 = await userManager.FindByEmailAsync(parent2Email);
        if (parent2 == null)
        {
            parent2 = new ApplicationUser
            {
                UserName = parent2Email,
                Email = parent2Email,
                FullName = "Marie Dubois",
                EmailConfirmed = true,
                CreditBalance = 15.00m
            };
            var res = await userManager.CreateAsync(parent2, "Parent123!");
            if (res.Succeeded)
            {
                await userManager.AddToRoleAsync(parent2, "Parent");
            }
        }

        const string parent3Email = "marc.bouchard@exemple.com";
        var parent3 = await userManager.FindByEmailAsync(parent3Email);
        if (parent3 == null)
        {
            parent3 = new ApplicationUser
            {
                UserName = parent3Email,
                Email = parent3Email,
                FullName = "Marc Bouchard",
                EmailConfirmed = true,
                CreditBalance = 0.00m
            };
            var res = await userManager.CreateAsync(parent3, "Parent123!");
            if (res.Succeeded)
            {
                await userManager.AddToRoleAsync(parent3, "Parent");
            }
        }

        // Allergies
        if (!await context.Allergies.AnyAsync())
        {
            var allergies = new List<Allergy>
            {
                new() { Name = "Arachides" },
                new() { Name = "Produits laitiers" },
                new() { Name = "Gluten" },
                new() { Name = "Œufs" },
                new() { Name = "Soja" },
                new() { Name = "Fruits de mer" },
                new() { Name = "Noix" },
                new() { Name = "Moutarde" },
                new() { Name = "Sésame" }
            };
            context.Allergies.AddRange(allergies);
            await context.SaveChangesAsync();
        }

        // Enfants
        if (!await context.Children.AnyAsync() && parentUser != null && parent2 != null && parent3 != null)
        {
            var peanut = await context.Allergies.FirstOrDefaultAsync(a => a.Name == "Arachides");
            var dairy = await context.Allergies.FirstOrDefaultAsync(a => a.Name == "Produits laitiers");
            var gluten = await context.Allergies.FirstOrDefaultAsync(a => a.Name == "Gluten");
            var eggs = await context.Allergies.FirstOrDefaultAsync(a => a.Name == "Œufs");
            var soy = await context.Allergies.FirstOrDefaultAsync(a => a.Name == "Soja");

            var children = new List<Child>
            {
                new() { ParentId = parentUser.Id, FirstName = "Emma", LastName = "Tremblay", ClassNumber = "E-31", FoodPreferences = "Sans ketchup, sauce a part" },
                new() { ParentId = parentUser.Id, FirstName = "Lucas", LastName = "Tremblay", ClassNumber = "E-42", FoodPreferences = "Sans fromage" },
                new() { ParentId = parent2.Id, FirstName = "Felix", LastName = "Dubois", ClassNumber = "E-31", FoodPreferences = "Portion normale" },
                new() { ParentId = parent2.Id, FirstName = "Chloe", LastName = "Dubois", ClassNumber = "E-33", FoodPreferences = "Bien cuit" },
                new() { ParentId = parent3.Id, FirstName = "Thomas", LastName = "Bouchard", ClassNumber = "E-33", FoodPreferences = "Pas de sauce mayonnaise" },
                new() { ParentId = parent3.Id, FirstName = "Lea", LastName = "Bouchard", ClassNumber = "E-42", FoodPreferences = "Sans oignons" }
            };

            context.Children.AddRange(children);
            await context.SaveChangesAsync();

            if (peanut != null)
            {
                context.ChildAllergies.Add(new ChildAllergy { ChildId = children[0].Id, AllergyId = peanut.Id });
                context.ChildAllergies.Add(new ChildAllergy { ChildId = children[5].Id, AllergyId = peanut.Id });
            }
            if (dairy != null && gluten != null)
            {
                context.ChildAllergies.Add(new ChildAllergy { ChildId = children[1].Id, AllergyId = dairy.Id });
                context.ChildAllergies.Add(new ChildAllergy { ChildId = children[1].Id, AllergyId = gluten.Id });
            }
            if (eggs != null)
            {
                context.ChildAllergies.Add(new ChildAllergy { ChildId = children[2].Id, AllergyId = eggs.Id });
            }
            if (soy != null)
            {
                context.ChildAllergies.Add(new ChildAllergy { ChildId = children[4].Id, AllergyId = soy.Id });
            }
            await context.SaveChangesAsync();
        }

        // Catalogue de repas
        if (!await context.Meals.AnyAsync())
        {
            var catalog = new List<Meal>
            {
                new() { Name = "Poulet rôti et riz aux légumes", Description = "Poitrine de poulet marinee aux herbes, riz basmati et petits pois.", Price = 7.50m, IngredientsAndAllergens = "Poulet, riz, carottes, celeri (Sans gluten)", IsPopular = true },
                new() { Name = "Super macaroni crémeux au fromage", Description = "Pates coudees au cheddar doux quebecois gratine au four.", Price = 6.50m, IngredientsAndAllergens = "Pates, lait, beurre, fromage cheddar (Contient: Produits laitiers, Gluten)", IsPopular = true },
                new() { Name = "Boulettes végé à la sauce tomate", Description = "Boulettes de lentilles et pois chiches maison avec puree doree.", Price = 7.00m, IngredientsAndAllergens = "Lentilles, pois chiches, sauce tomate (Contient: Soja, Arachides)", IsPopular = false },
                new() { Name = "Filet de poisson pané et haricots", Description = "Filet de morue croustillant avec quartiers de citron et haricots verts.", Price = 7.50m, IngredientsAndAllergens = "Poisson blanc, chapelure de ble, oeufs (Contient: Fruits de mer, Gluten, Œufs)", IsPopular = false },
                new() { Name = "Pâté chinois traditionnel", Description = "Boeuf hache assaisonne, mais en creme et puree de pommes de terre.", Price = 7.25m, IngredientsAndAllergens = "Boeuf hache, mais, pommes de terre, beurre (Contient: Produits laitiers)", IsPopular = true },
                new() { Name = "Spaghetti à la bolognaise maison", Description = "Pates spaghetti avec mijote de boeuf hache maigre et parmesan.", Price = 6.75m, IngredientsAndAllergens = "Pates, boeuf, tomates, parmesan (Contient: Gluten, Produits laitiers)", IsPopular = true },
                new() { Name = "Crêpes dorées au sirop d'érable", Description = "Trois crepes moelleuses servies avec fruits frais et pur sirop d'erable.", Price = 6.50m, IngredientsAndAllergens = "Farine de ble, lait, oeufs (Contient: Gluten, Produits laitiers, Œufs)", IsPopular = false },
                new() { Name = "Wrap au poulet et salade César", Description = "Lanieres de poulet grille, salade romaine et sauce legere en tortilla.", Price = 7.15m, IngredientsAndAllergens = "Poulet, tortilla de ble, sauce Cesar (Contient: Gluten, Produits laitiers)", IsPopular = false },
                new() { Name = "Soupe-repas poulet et nouilles alphabet", Description = "Bouillon de poulet maison, legumes cubes et nouilles alphabet.", Price = 6.50m, IngredientsAndAllergens = "Poulet, bouillon, carottes, pates (Contient: Gluten)", IsPopular = true },
                new() { Name = "Brontoburger au boeuf Miam Santé", Description = "Galette de boeuf pur boeuf sur pain ble entier avec laitue.", Price = 7.20m, IngredientsAndAllergens = "Boeuf, pain ble entier (Contient: Gluten, Sésame)", IsPopular = true },
                new() { Name = "Cheeseburger Miam Santé au cheddar", Description = "Galette de boeuf juteuse garnie d'une tranche de cheddar fondant.", Price = 7.40m, IngredientsAndAllergens = "Boeuf, cheddar, pain (Contient: Gluten, Produits laitiers, Sésame)", IsPopular = true },
                new() { Name = "Brunch Innov - Jambon et gaufre", Description = "Jambon effiloche artisanal, gaufre maison doree et compote.", Price = 7.20m, IngredientsAndAllergens = "Jambon, farine, oeufs, lait (Contient: Gluten, Œufs, Produits laitiers)", IsPopular = false },
                new() { Name = "Lasagne classique gratinée", Description = "Etages de pates larges, sauce a la viande et mozzarella gratinee.", Price = 7.50m, IngredientsAndAllergens = "Pates, boeuf, sauce tomate, fromage (Contient: Gluten, Produits laitiers)", IsPopular = true },
                new() { Name = "Croque-ado au jambon et fromage", Description = "Pain dore croustillant avec jambon blanc et fromage suisse fondant.", Price = 6.75m, IngredientsAndAllergens = "Pain, jambon, fromage (Contient: Gluten, Produits laitiers)", IsPopular = false },
                new() { Name = "Ragoût de boulettes réconfortant", Description = "Boulettes mijotees dans une sauce brune onctueuse et legumes racines.", Price = 7.30m, IngredientsAndAllergens = "Porc, boeuf, sauce brune (Contient: Gluten)", IsPopular = false },
                new() { Name = "Croquettes de poulet croustillantes", Description = "Morceaux de poulet tendres servis avec riz aux carottes.", Price = 6.95m, IngredientsAndAllergens = "Poulet, chapelure de ble (Contient: Gluten, Œufs)", IsPopular = true },
                new() { Name = "Pizza froide à la sauce tomate", Description = "Parts de pizza artisanale a la sauce tomate maison et herbes douces.", Price = 6.80m, IngredientsAndAllergens = "Pate a pizza, sauce tomate, huile (Contient: Gluten)", IsPopular = false },
                new() { Name = "Couscous aux saucisses douces", Description = "Semoule de couscous legere avec courgettes, carottes et saucisses douces.", Price = 7.25m, IngredientsAndAllergens = "Semoule de ble, bouillon (Contient: Gluten)", IsPopular = false },
                new() { Name = "Salade de pâtes au thon et maïs", Description = "Pates rotini, thon blanc floconneux, mais doux et vinaigrette douce.", Price = 6.85m, IngredientsAndAllergens = "Pates, thon, oeufs (Contient: Fruits de mer, Gluten, Œufs)", IsPopular = false },
                new() { Name = "Duo bagel au poulet et crudités", Description = "Bagel au poulet assaisonne accompagne de batonnets de carottes.", Price = 7.10m, IngredientsAndAllergens = "Pain bagel, poulet, celeri (Contient: Gluten, Sésame)", IsPopular = false },
                new() { Name = "Poulet Général Tao doux sur riz", Description = "Lanieres de poulet croustillantes et sauce sucree-salee sur riz.", Price = 7.50m, IngredientsAndAllergens = "Poulet, sauce soja, riz (Contient: Soja, Gluten)", IsPopular = true }
            };

            context.Meals.AddRange(catalog);
            await context.SaveChangesAsync();
        }

        // Favoris
        var allChildren = await context.Children.ToListAsync();
        var allMeals = await context.Meals.ToListAsync();

        if (allChildren.Count >= 2 && allMeals.Count >= 6 && !await context.FavoriteMeals.AnyAsync())
        {
            var emma = allChildren.First(c => c.FirstName == "Emma");
            var lucas = allChildren.First(c => c.FirstName == "Lucas");

            context.FavoriteMeals.AddRange(
                new FavoriteMeal { ChildId = emma.Id, MealId = allMeals[1].Id },
                new FavoriteMeal { ChildId = emma.Id, MealId = allMeals[4].Id },
                new FavoriteMeal { ChildId = emma.Id, MealId = allMeals[15].Id },
                new FavoriteMeal { ChildId = lucas.Id, MealId = allMeals[0].Id },
                new FavoriteMeal { ChildId = lucas.Id, MealId = allMeals[5].Id },
                new FavoriteMeal { ChildId = lucas.Id, MealId = allMeals[8].Id }
            );
            await context.SaveChangesAsync();
        }

        // Menus quotidiens (mois courant + décembre 2026 complet)
        if (allMeals.Count >= 3)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            await SeedMonthMenusAsync(context, allMeals, today.Year, today.Month, seed: today.Year * 100 + today.Month);
            if (today.Year != 2026 || today.Month != 12)
            {
                await SeedMonthMenusAsync(context, allMeals, 2026, 12, seed: 202612);
            }
        }

        // Commandes initiales pour le mois courant
        var currentToday = DateOnly.FromDateTime(DateTime.Today);
        bool hasOrdersThisMonth = await context.Orders.AnyAsync(o =>
            o.OrderDate.Year == currentToday.Year && o.OrderDate.Month == currentToday.Month);

        if (!hasOrdersThisMonth && allChildren.Count >= 4)
        {
            var menus = await context.DailyMenus
                .Include(dm => dm.DailyMenuMeals)
                    .ThenInclude(dmm => dmm.Meal)
                .Where(dm => dm.MenuDate.Year == currentToday.Year && dm.MenuDate.Month == currentToday.Month && !dm.IsClosed)
                .OrderBy(dm => dm.MenuDate)
                .ToListAsync();

            var sampleOrders = new List<Order>();
            var targetMenu = menus.FirstOrDefault(m => m.MenuDate >= currentToday) ?? menus.LastOrDefault();

            if (targetMenu != null && targetMenu.DailyMenuMeals.Count >= 3)
            {
                var m1 = targetMenu.DailyMenuMeals.ElementAt(0).Meal;
                var m2 = targetMenu.DailyMenuMeals.ElementAt(1).Meal;
                var m3 = targetMenu.DailyMenuMeals.ElementAt(2).Meal;

                sampleOrders.Add(new Order
                {
                    ChildId = allChildren[0].Id,
                    MealId = m1.Id,
                    DailyMenuId = targetMenu.Id,
                    OrderDate = targetMenu.MenuDate,
                    HasExtraPortion = false,
                    TotalPrice = m1.Price,
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                });

                sampleOrders.Add(new Order
                {
                    ChildId = allChildren[2].Id,
                    MealId = m1.Id,
                    DailyMenuId = targetMenu.Id,
                    OrderDate = targetMenu.MenuDate,
                    HasExtraPortion = true,
                    TotalPrice = m1.Price + 1.50m,
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow.AddDays(-3)
                });

                sampleOrders.Add(new Order
                {
                    ChildId = allChildren[3].Id,
                    MealId = m2.Id,
                    DailyMenuId = targetMenu.Id,
                    OrderDate = targetMenu.MenuDate,
                    HasExtraPortion = false,
                    TotalPrice = m2.Price,
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                });

                sampleOrders.Add(new Order
                {
                    ChildId = allChildren[4].Id,
                    MealId = m2.Id,
                    DailyMenuId = targetMenu.Id,
                    OrderDate = targetMenu.MenuDate,
                    HasExtraPortion = true,
                    TotalPrice = m2.Price + 1.50m,
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                });

                sampleOrders.Add(new Order
                {
                    ChildId = allChildren[5].Id,
                    MealId = m3.Id,
                    DailyMenuId = targetMenu.Id,
                    OrderDate = targetMenu.MenuDate,
                    HasExtraPortion = false,
                    TotalPrice = m3.Price,
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                });
            }

            if (sampleOrders.Any())
            {
                context.Orders.AddRange(sampleOrders);
                await context.SaveChangesAsync();
            }
        }
    }

    private static async Task SeedMonthMenusAsync(
        ApplicationDbContext context,
        List<Meal> allMeals,
        int year,
        int month,
        int seed)
    {
        int daysInMonth = DateTime.DaysInMonth(year, month);
        var existingDates = await context.DailyMenus
            .Where(dm => dm.MenuDate.Year == year && dm.MenuDate.Month == month)
            .Select(dm => dm.MenuDate)
            .ToHashSetAsync();

        var rng = new Random(seed);
        bool addedAny = false;

        for (int day = 1; day <= daysInMonth; day++)
        {
            var menuDate = new DateOnly(year, month, day);
            if (menuDate.DayOfWeek == DayOfWeek.Saturday || menuDate.DayOfWeek == DayOfWeek.Sunday)
            {
                continue;
            }

            if (existingDates.Contains(menuDate))
            {
                continue;
            }

            // Fermé le 25 décembre (Noël)
            bool isClosed = (month == 12 && day == 25);

            var dailyMenu = new DailyMenu
            {
                MenuDate = menuDate,
                IsClosed = isClosed
            };
            context.DailyMenus.Add(dailyMenu);
            await context.SaveChangesAsync();

            if (!isClosed)
            {
                var shuffled = allMeals.OrderBy(_ => rng.Next()).Take(3).ToList();
                context.DailyMenuMeals.AddRange(
                    new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = shuffled[0].Id },
                    new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = shuffled[1].Id },
                    new DailyMenuMeal { DailyMenuId = dailyMenu.Id, MealId = shuffled[2].Id }
                );
            }
            addedAny = true;
        }

        if (addedAny)
        {
            await context.SaveChangesAsync();
        }
    }
}
