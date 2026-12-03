using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartLunch.Data;
using SmartLunch.Models;

namespace SmartLunch.Services;

public class PaymentOptions
{
    public bool EnableDevValidation { get; set; } = true;
    public StripePaymentOptions Stripe { get; set; } = new();
    public PayPalPaymentOptions PayPal { get; set; } = new();

    public bool IsStripeConfigured =>
        !string.IsNullOrWhiteSpace(Stripe.PublishableKey) &&
        !string.IsNullOrWhiteSpace(Stripe.SecretKey);

    public bool IsPayPalConfigured =>
        !string.IsNullOrWhiteSpace(PayPal.ClientId) &&
        !string.IsNullOrWhiteSpace(PayPal.ClientSecret);
}

public class StripePaymentOptions
{
    public string PublishableKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
}

public class PayPalPaymentOptions
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string Mode { get; set; } = "Sandbox";
}

public interface ICreditTopUpService
{
    bool IsDevValidationEnabled { get; }
    bool IsStripeConfigured { get; }
    bool IsPayPalConfigured { get; }
    bool IsProviderConfigured(string provider);

    Task<(bool Success, string Message, CreditTopUpOrder? Order)> CreateTopUpOrderAsync(string parentId, decimal amount, string paymentProvider);
    Task<CreditTopUpOrder?> GetParentTopUpOrderAsync(string parentId, int orderId);
    Task<List<CreditTopUpOrder>> GetPendingTopUpOrdersAsync(string parentId);
    Task<(bool Success, string Message)> CompleteTopUpOrderDevAsync(string parentId, int orderId);
    Task<(bool Success, string Message)> CreateAndCompleteDevAsync(string parentId, decimal amount, string paymentProvider);
    Task<(bool Success, string Message)> CancelTopUpOrderAsync(string parentId, int orderId);
}

public class CreditTopUpService : ICreditTopUpService
{
    public const decimal MinAmount = 1.00m;
    public const decimal MaxAmount = 500.00m;

    private readonly ApplicationDbContext _context;
    private readonly PaymentOptions _paymentOptions;

    public CreditTopUpService(ApplicationDbContext context, IOptions<PaymentOptions> paymentOptions)
    {
        _context = context;
        _paymentOptions = paymentOptions.Value;
    }

    public bool IsDevValidationEnabled => _paymentOptions.EnableDevValidation;
    public bool IsStripeConfigured => _paymentOptions.IsStripeConfigured;
    public bool IsPayPalConfigured => _paymentOptions.IsPayPalConfigured;

    public bool IsProviderConfigured(string provider) => NormalizeProvider(provider) switch
    {
        "Stripe" => _paymentOptions.IsStripeConfigured,
        "PayPal" => _paymentOptions.IsPayPalConfigured,
        _ => false
    };

    public async Task<(bool Success, string Message, CreditTopUpOrder? Order)> CreateTopUpOrderAsync(
        string parentId,
        decimal amount,
        string paymentProvider)
    {
        var validationError = ValidateTopUpRequest(amount, paymentProvider, out var normalizedProvider, out var roundedAmount);
        if (validationError != null)
        {
            return (false, validationError, null);
        }

        bool parentExists = await _context.Users.AsNoTracking().AnyAsync(u => u.Id == parentId);
        if (!parentExists)
        {
            return (false, "Compte parent introuvable.", null);
        }

        var order = new CreditTopUpOrder
        {
            ParentId = parentId,
            ReferenceCode = GenerateReferenceCode(),
            Amount = roundedAmount,
            PaymentProvider = normalizedProvider,
            Status = "Pending",
            IsDevValidated = false,
            CreatedAt = DateTime.UtcNow
        };

        _context.CreditTopUpOrders.Add(order);
        await _context.SaveChangesAsync();

        return (true, $"Commande d'ajout de crédits {order.ReferenceCode} créée ({normalizedProvider}).", order);
    }

    public async Task<CreditTopUpOrder?> GetParentTopUpOrderAsync(string parentId, int orderId)
    {
        return await _context.CreditTopUpOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == orderId && o.ParentId == parentId);
    }

    public async Task<List<CreditTopUpOrder>> GetPendingTopUpOrdersAsync(string parentId)
    {
        return await _context.CreditTopUpOrders
            .AsNoTracking()
            .Where(o => o.ParentId == parentId && o.Status == "Pending")
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();
    }

    public async Task<(bool Success, string Message)> CompleteTopUpOrderDevAsync(string parentId, int orderId)
    {
        if (!_paymentOptions.EnableDevValidation)
        {
            return (false, "La validation en mode DEV est désactivée dans cet environnement.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var order = await _context.CreditTopUpOrders
            .FirstOrDefaultAsync(o => o.Id == orderId && o.ParentId == parentId);

        if (order == null)
        {
            return (false, "Commande d'ajout de crédits introuvable.");
        }

        if (order.Status == "Completed")
        {
            return (false, "Cette commande d'ajout de crédits a déjà été validée.");
        }

        if (order.Status != "Pending")
        {
            return (false, "Cette commande d'ajout de crédits ne peut plus être validée.");
        }

        var parent = await _context.Users.FirstOrDefaultAsync(u => u.Id == parentId);
        if (parent == null)
        {
            return (false, "Compte parent introuvable.");
        }

        order.Status = "Completed";
        order.IsDevValidated = true;
        order.CompletedAt = DateTime.UtcNow;

        parent.CreditBalance += order.Amount;

        _context.CreditTransactions.Add(new CreditTransaction
        {
            ParentId = parent.Id,
            Amount = order.Amount,
            Type = "Added",
            CreatedAt = DateTime.UtcNow,
            Description = $"Recharge de crédits via {order.PaymentProvider} (Validation DEV · {order.ReferenceCode})"
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Commande {order.ReferenceCode} validée (DEV). {order.Amount:C2} ajoutés via {order.PaymentProvider}. Nouveau solde : {parent.CreditBalance:C2}.");
    }

    public async Task<(bool Success, string Message)> CreateAndCompleteDevAsync(
        string parentId,
        decimal amount,
        string paymentProvider)
    {
        if (!_paymentOptions.EnableDevValidation)
        {
            return (false, "La validation en mode DEV est désactivée dans cet environnement.");
        }

        var validationError = ValidateTopUpRequest(amount, paymentProvider, out var normalizedProvider, out var roundedAmount);
        if (validationError != null)
        {
            return (false, validationError);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var parent = await _context.Users.FirstOrDefaultAsync(u => u.Id == parentId);
        if (parent == null)
        {
            return (false, "Compte parent introuvable.");
        }

        var now = DateTime.UtcNow;
        var order = new CreditTopUpOrder
        {
            ParentId = parent.Id,
            ReferenceCode = GenerateReferenceCode(),
            Amount = roundedAmount,
            PaymentProvider = normalizedProvider,
            Status = "Completed",
            IsDevValidated = true,
            CreatedAt = now,
            CompletedAt = now
        };

        _context.CreditTopUpOrders.Add(order);
        parent.CreditBalance += roundedAmount;

        _context.CreditTransactions.Add(new CreditTransaction
        {
            ParentId = parent.Id,
            Amount = roundedAmount,
            Type = "Added",
            CreatedAt = now,
            Description = $"Recharge de crédits via {normalizedProvider} (Validation DEV · {order.ReferenceCode})"
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Commande {order.ReferenceCode} validée (DEV). {roundedAmount:C2} ajoutés via {normalizedProvider}. Nouveau solde : {parent.CreditBalance:C2}.");
    }

    public async Task<(bool Success, string Message)> CancelTopUpOrderAsync(string parentId, int orderId)
    {
        var order = await _context.CreditTopUpOrders
            .FirstOrDefaultAsync(o => o.Id == orderId && o.ParentId == parentId);

        if (order == null)
        {
            return (false, "Commande d'ajout de crédits introuvable.");
        }

        if (order.Status != "Pending")
        {
            return (false, "Seule une commande en attente peut être annulée.");
        }

        order.Status = "Cancelled";
        await _context.SaveChangesAsync();

        return (true, $"La commande d'ajout de crédits {order.ReferenceCode} a été annulée.");
    }

    private static string? ValidateTopUpRequest(
        decimal amount,
        string paymentProvider,
        out string normalizedProvider,
        out decimal roundedAmount)
    {
        roundedAmount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        normalizedProvider = NormalizeProvider(paymentProvider);

        if (roundedAmount < MinAmount || roundedAmount > MaxAmount)
        {
            return $"Le montant de recharge doit être compris entre {MinAmount:C2} et {MaxAmount:C2}.";
        }

        if (string.IsNullOrEmpty(normalizedProvider))
        {
            return "Veuillez choisir une méthode de paiement valide (Stripe ou PayPal).";
        }

        return null;
    }

    private static string NormalizeProvider(string? provider)
    {
        if (string.Equals(provider?.Trim(), "Stripe", StringComparison.OrdinalIgnoreCase))
            return "Stripe";
        if (string.Equals(provider?.Trim(), "PayPal", StringComparison.OrdinalIgnoreCase))
            return "PayPal";
        return string.Empty;
    }

    private static string GenerateReferenceCode()
    {
        string suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3));
        return $"SL-CR-{DateTime.UtcNow:yyyyMMdd}-{suffix}";
    }
}
