using System.Net;
using System.Text.Encodings.Web;
using Microsoft.Extensions.Options;
using Resend;

namespace SmartLunch.Services;

public class EmailOptions
{
    public string From { get; set; } = "SmartLunch <onboarding@resend.dev>";
    public string ApiKey { get; set; } = string.Empty;
    public bool EnableDevFallback { get; set; } = true;
}

public class EmailSendResult
{
    public bool Success { get; init; }
    public bool UsedDevFallback { get; init; }
    public Guid? EmailId { get; init; }
    public string? ErrorMessage { get; init; }
}

public interface IEmailService
{
    bool IsResendConfigured { get; }
    bool IsDevFallbackEnabled { get; }

    Task<EmailSendResult> SendEmailVerificationAsync(
        string toEmail,
        string fullName,
        string verificationUrl,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Service d'envoi de courriels transactionnels basé sur le SDK officiel Resend (.NET).
/// Inclut clé d'idempotence, reprises avec backoff sur erreurs réseau / 5xx / 429,
/// et un mode de secours DEV lorsque aucune clé API Resend n'est configurée localement.
/// </summary>
public class ResendEmailService : IEmailService
{
    private const int MaxAttempts = 3;

    private readonly IServiceProvider _serviceProvider;
    private readonly EmailOptions _options;
    private readonly ILogger<ResendEmailService> _logger;
    private readonly string _resolvedApiKey;

    public ResendEmailService(
        IServiceProvider serviceProvider,
        IOptions<EmailOptions> options,
        ILogger<ResendEmailService> logger)
    {
        _serviceProvider = serviceProvider;
        _options = options.Value;
        _logger = logger;
        _resolvedApiKey = ResolveApiKey(_options.ApiKey);
    }

    public bool IsResendConfigured => !string.IsNullOrWhiteSpace(_resolvedApiKey);
    public bool IsDevFallbackEnabled => _options.EnableDevFallback;

    public static string ResolveApiKey(string? configuredKey)
    {
        var fromEnvPrimary = Environment.GetEnvironmentVariable("RESEND_API_KEY");
        if (!string.IsNullOrWhiteSpace(fromEnvPrimary))
            return fromEnvPrimary.Trim();

        var fromEnvDotNet = Environment.GetEnvironmentVariable("RESEND_APITOKEN");
        if (!string.IsNullOrWhiteSpace(fromEnvDotNet))
            return fromEnvDotNet.Trim();

        return configuredKey?.Trim() ?? string.Empty;
    }

    public async Task<EmailSendResult> SendEmailVerificationAsync(
        string toEmail,
        string fullName,
        string verificationUrl,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (!IsResendConfigured)
        {
            if (_options.EnableDevFallback)
            {
                _logger.LogWarning(
                    "[DEV EMAIL FALLBACK] Aucune clé API Resend configurée. Lien de vérification pour {Email} : {VerificationUrl}",
                    toEmail,
                    verificationUrl);

                return new EmailSendResult
                {
                    Success = true,
                    UsedDevFallback = true
                };
            }

            _logger.LogError("Impossible d'envoyer le courriel de vérification à {Email} : clé API Resend manquante.", toEmail);
            return new EmailSendResult
            {
                Success = false,
                ErrorMessage = "Le service d'envoi de courriels Resend n'est pas configuré."
            };
        }

        string safeName = HtmlEncoder.Default.Encode(string.IsNullOrWhiteSpace(fullName) ? "Parent" : fullName.Trim());
        string safeUrl = HtmlEncoder.Default.Encode(verificationUrl);

        var message = new EmailMessage
        {
            From = string.IsNullOrWhiteSpace(_options.From) ? "SmartLunch <onboarding@resend.dev>" : _options.From,
            Subject = "Vérifiez votre adresse courriel - SmartLunch",
            HtmlBody = BuildVerificationHtml(safeName, safeUrl),
            TextBody = BuildVerificationText(fullName, verificationUrl)
        };
        message.To.Add(toEmail);

        return await SendWithRetryAsync(message, idempotencyKey, toEmail, cancellationToken);
    }

    private async Task<EmailSendResult> SendWithRetryAsync(
        EmailMessage message,
        string idempotencyKey,
        string toEmail,
        CancellationToken cancellationToken)
    {
        var resend = _serviceProvider.GetRequiredService<IResend>();

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                var response = await resend.EmailSendAsync(idempotencyKey, message, cancellationToken);
                if (response.Success)
                {
                    _logger.LogInformation(
                        "Courriel de vérification envoyé via Resend à {Email} (EmailId={EmailId}, IdempotencyKey={IdempotencyKey}).",
                        toEmail,
                        response.Content,
                        idempotencyKey);

                    return new EmailSendResult
                    {
                        Success = true,
                        EmailId = response.Content
                    };
                }

                var ex = response.Exception;
                var statusCode = ex?.StatusCode;
                bool shouldRetry = ShouldRetry(statusCode, ex?.IsTransient == true);

                if (shouldRetry && attempt < MaxAttempts)
                {
                    var delay = GetRetryDelay(attempt, ex?.Limits?.RetryAfter ?? response.Limits?.RetryAfter);
                    _logger.LogWarning(
                        "Échec temporaire Resend ({StatusCode}) lors de l'envoi à {Email}. Nouvelle tentative {Attempt}/{Max} dans {DelayMs} ms.",
                        statusCode,
                        toEmail,
                        attempt + 1,
                        MaxAttempts,
                        delay.TotalMilliseconds);

                    await Task.Delay(delay, cancellationToken);
                    continue;
                }

                string errorDetail = ex?.Message ?? "Erreur inconnue de l'API Resend.";
                _logger.LogError(
                    "Échec d'envoi Resend vers {Email} (Status={StatusCode}, Error={Error}).",
                    toEmail,
                    statusCode,
                    errorDetail);

                return new EmailSendResult
                {
                    Success = false,
                    ErrorMessage = errorDetail
                };
            }
            catch (HttpRequestException ex) when (attempt < MaxAttempts)
            {
                var delay = GetRetryDelay(attempt, retryAfterSeconds: null);
                _logger.LogWarning(
                    ex,
                    "Erreur réseau lors de l'envoi Resend à {Email}. Nouvelle tentative {Attempt}/{Max} dans {DelayMs} ms.",
                    toEmail,
                    attempt + 1,
                    MaxAttempts,
                    delay.TotalMilliseconds);

                await Task.Delay(delay, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur inattendue lors de l'envoi du courriel Resend à {Email}.", toEmail);
                return new EmailSendResult
                {
                    Success = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        return new EmailSendResult
        {
            Success = false,
            ErrorMessage = "L'envoi du courriel via Resend a échoué après plusieurs tentatives."
        };
    }

    private static bool ShouldRetry(HttpStatusCode? statusCode, bool isTransient)
    {
        if (isTransient) return true;
        if (statusCode == null) return true;

        int code = (int)statusCode.Value;
        return code == 429 || code >= 500;
    }

    private static TimeSpan GetRetryDelay(int attempt, long? retryAfterSeconds)
    {
        if (retryAfterSeconds.HasValue && retryAfterSeconds.Value > 0)
        {
            return TimeSpan.FromSeconds(Math.Min(retryAfterSeconds.Value, 10));
        }

        // Backoff exponentiel simple : 500 ms, 1 500 ms
        return TimeSpan.FromMilliseconds(500 * Math.Pow(2, attempt - 1));
    }

    private static string BuildVerificationHtml(string safeName, string safeUrl) => $"""
        <!DOCTYPE html>
        <html lang="fr">
        <head><meta charset="utf-8" /></head>
        <body style="margin:0;padding:0;background-color:#f7f6f2;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;color:#171715;">
          <table width="100%" cellpadding="0" cellspacing="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table width="100%" cellpadding="0" cellspacing="0" style="max-width:540px;background-color:#ffffff;border:1px solid #e5e3dc;border-radius:16px;padding:32px;">
                  <tr>
                    <td>
                      <div style="font-size:20px;font-weight:700;color:#194333;margin-bottom:16px;">SmartLunch</div>
                      <h1 style="font-size:22px;margin:0 0 12px 0;color:#171715;">Vérifiez votre adresse courriel</h1>
                      <p style="font-size:15px;line-height:1.6;color:#57564f;margin:0 0 20px 0;">
                        Bonjour {safeName},<br/><br/>
                        Merci d'avoir créé un compte sur <strong>SmartLunch</strong>. Cliquez sur le bouton ci-dessous pour confirmer votre adresse courriel et activer votre compte :
                      </p>
                      <p style="margin:24px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#194333;color:#ffffff;text-decoration:none;font-weight:600;font-size:15px;padding:12px 24px;border-radius:8px;">
                          Vérifier mon adresse courriel
                        </a>
                      </p>
                      <p style="font-size:13px;line-height:1.5;color:#8a887f;margin:20px 0 0 0;">
                        Si le bouton ne fonctionne pas, copiez et collez ce lien dans votre navigateur :<br/>
                        <a href="{safeUrl}" style="color:#194333;word-break:break-all;">{safeUrl}</a>
                      </p>
                      <hr style="border:none;border-top:1px solid #e5e3dc;margin:24px 0 16px 0;" />
                      <p style="font-size:12px;color:#8a887f;margin:0;">
                        Si vous n'êtes pas à l'origine de cette inscription, vous pouvez ignorer ce courriel.
                      </p>
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

    private static string BuildVerificationText(string fullName, string verificationUrl)
    {
        var name = string.IsNullOrWhiteSpace(fullName) ? "Parent" : fullName.Trim();
        return $"Bonjour {name},\n\n" +
               "Merci d'avoir créé un compte sur SmartLunch.\n" +
               "Veuillez confirmer votre adresse courriel en ouvrant le lien suivant :\n\n" +
               $"{verificationUrl}\n\n" +
               "Si vous n'êtes pas à l'origine de cette inscription, vous pouvez ignorer ce message.";
    }
}
