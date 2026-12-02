using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartLunch.Models;

namespace SmartLunch.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<School> Schools { get; set; } = null!;
    public DbSet<Child> Children { get; set; } = null!;
    public DbSet<Allergy> Allergies { get; set; } = null!;
    public DbSet<ChildAllergy> ChildAllergies { get; set; } = null!;
    public DbSet<Meal> Meals { get; set; } = null!;
    public DbSet<FavoriteMeal> FavoriteMeals { get; set; } = null!;
    public DbSet<DailyMenu> DailyMenus { get; set; } = null!;
    public DbSet<DailyMenuMeal> DailyMenuMeals { get; set; } = null!;
    public DbSet<Order> Orders { get; set; } = null!;
    public DbSet<CreditTransaction> CreditTransactions { get; set; } = null!;
    public DbSet<CreditTopUpOrder> CreditTopUpOrders { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Clés composites et index uniques
        builder.Entity<ChildAllergy>()
            .HasKey(ca => new { ca.ChildId, ca.AllergyId });

        builder.Entity<FavoriteMeal>()
            .HasKey(fm => new { fm.ChildId, fm.MealId });

        builder.Entity<DailyMenuMeal>()
            .HasKey(dmm => new { dmm.DailyMenuId, dmm.MealId });

        // Un seul menu quotidien par école et par date
        builder.Entity<DailyMenu>()
            .HasIndex(dm => new { dm.SchoolId, dm.MenuDate })
            .IsUnique();

        builder.Entity<School>()
            .HasIndex(s => s.City);

        builder.Entity<School>()
            .HasIndex(s => s.Name);

        // Relations
        builder.Entity<ApplicationUser>()
            .HasOne(u => u.School)
            .WithMany(s => s.Users)
            .HasForeignKey(u => u.SchoolId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<Child>()
            .HasOne(c => c.Parent)
            .WithMany(u => u.Children)
            .HasForeignKey(c => c.ParentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Child>()
            .HasOne(c => c.School)
            .WithMany(s => s.Children)
            .HasForeignKey(c => c.SchoolId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<DailyMenu>()
            .HasOne(dm => dm.School)
            .WithMany(s => s.DailyMenus)
            .HasForeignKey(dm => dm.SchoolId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<ChildAllergy>()
            .HasOne(ca => ca.Child)
            .WithMany(c => c.ChildAllergies)
            .HasForeignKey(ca => ca.ChildId);

        builder.Entity<ChildAllergy>()
            .HasOne(ca => ca.Allergy)
            .WithMany(a => a.ChildAllergies)
            .HasForeignKey(ca => ca.AllergyId);

        builder.Entity<FavoriteMeal>()
            .HasOne(fm => fm.Child)
            .WithMany(c => c.FavoriteMeals)
            .HasForeignKey(fm => fm.ChildId);

        builder.Entity<FavoriteMeal>()
            .HasOne(fm => fm.Meal)
            .WithMany(m => m.FavoriteMeals)
            .HasForeignKey(fm => fm.MealId);

        builder.Entity<DailyMenuMeal>()
            .HasOne(dmm => dmm.DailyMenu)
            .WithMany(dm => dm.DailyMenuMeals)
            .HasForeignKey(dmm => dmm.DailyMenuId);

        builder.Entity<DailyMenuMeal>()
            .HasOne(dmm => dmm.Meal)
            .WithMany(m => m.DailyMenuMeals)
            .HasForeignKey(dmm => dmm.MealId);

        builder.Entity<Order>()
            .HasOne(o => o.Child)
            .WithMany(c => c.Orders)
            .HasForeignKey(o => o.ChildId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Order>()
            .HasOne(o => o.Meal)
            .WithMany(m => m.Orders)
            .HasForeignKey(o => o.MealId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Order>()
            .HasOne(o => o.DailyMenu)
            .WithMany(dm => dm.Orders)
            .HasForeignKey(o => o.DailyMenuId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<CreditTransaction>()
            .HasOne(ct => ct.Parent)
            .WithMany(u => u.CreditTransactions)
            .HasForeignKey(ct => ct.ParentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<CreditTransaction>()
            .HasOne(ct => ct.Order)
            .WithMany(o => o.CreditTransactions)
            .HasForeignKey(ct => ct.OrderId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<CreditTopUpOrder>()
            .HasOne(o => o.Parent)
            .WithMany(u => u.CreditTopUpOrders)
            .HasForeignKey(o => o.ParentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<CreditTopUpOrder>()
            .HasIndex(o => o.ReferenceCode)
            .IsUnique();

        // Précision décimale
        builder.Entity<ApplicationUser>()
            .Property(u => u.CreditBalance)
            .HasPrecision(18, 2);

        builder.Entity<Meal>()
            .Property(m => m.Price)
            .HasPrecision(18, 2);

        builder.Entity<Order>()
            .Property(o => o.TotalPrice)
            .HasPrecision(18, 2);

        builder.Entity<CreditTransaction>()
            .Property(ct => ct.Amount)
            .HasPrecision(18, 2);

        builder.Entity<CreditTopUpOrder>()
            .Property(o => o.Amount)
            .HasPrecision(18, 2);
    }
}
