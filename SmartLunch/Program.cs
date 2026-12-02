using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Resend;
using SmartLunch.Data;
using SmartLunch.Models;
using SmartLunch.Services;

var builder = WebApplication.CreateBuilder(args);

var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                          ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Sur Azure App Service, place la base SQLite dans le dossier persistant ($HOME/data)
// afin que les données survivent aux redéploiements.
var sqliteBuilder = new SqliteConnectionStringBuilder(rawConnectionString);
if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME")) &&
    !Path.IsPathRooted(sqliteBuilder.DataSource))
{
    var azureHome = Environment.GetEnvironmentVariable("HOME") ?? "/home";
    sqliteBuilder.DataSource = Path.Combine(azureHome, "data", Path.GetFileName(sqliteBuilder.DataSource));
}

var dbDirectory = Path.GetDirectoryName(sqliteBuilder.DataSource);
if (!string.IsNullOrWhiteSpace(dbDirectory))
{
    Directory.CreateDirectory(dbDirectory);
}

var connectionString = sqliteBuilder.ToString();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Règles simplifiées pour les tests
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 4;
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = true;
        options.SignIn.RequireConfirmedEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// Hachage explicite des mots de passe (PBKDF2-HMAC-SHA512, 210 000 itérations, sel aléatoire 128 bits)
builder.Services.Replace(ServiceDescriptor.Scoped<IPasswordHasher<ApplicationUser>, SmartLunchPasswordHasher>());

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// En-têtes proxy HTTPS (requis derrière Azure App Service pour générer des liens https://)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Configuration Resend (SDK officiel .NET) et courriels transactionnels
builder.Services.AddOptions();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddHttpClient<ResendClient>();
builder.Services.Configure<ResendClientOptions>(options =>
{
    options.ApiToken = ResendEmailService.ResolveApiKey(builder.Configuration["Email:ApiKey"]);
    options.ThrowExceptions = false;
});
builder.Services.AddTransient<IResend, ResendClient>();
builder.Services.AddScoped<IEmailService, ResendEmailService>();

builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection("Payments"));

builder.Services.AddScoped<ISchoolService, SchoolService>();
builder.Services.AddScoped<IChildService, ChildService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ICreditTopUpService, CreditTopUpService>();
builder.Services.AddScoped<IMealService, MealService>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IUserService, UserService>();

builder.Services.AddControllersWithViews();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        await DbInitializer.InitializeAsync(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Erreur lors de l'initialisation de la base de données.");
    }
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Authentification avant autorisation
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
