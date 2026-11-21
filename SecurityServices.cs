using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace NTCUTrainingWeb;

public static class Passwords
{
    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] subkey = Rfc2898DeriveBytes.Pbkdf2(password, salt, 310_000, HashAlgorithmName.SHA256, 32);
        return $"310000.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(subkey)}";
    }
    public static bool Verify(string password, string encoded)
    {
        string[] parts = encoded.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int iterations) || iterations < 100_000) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[1]);
            var expected = Convert.FromBase64String(parts[2]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch { return false; }
    }
}
public sealed class MailService(IConfiguration config, IWebHostEnvironment env, ILogger<MailService> logger)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["Email:Host"]) && !string.IsNullOrWhiteSpace(config["Email:From"]);
    public async Task SendAsync(string to, string title, string body)
    {
        if (!IsConfigured)
        {
            if (env.IsDevelopment()) { logger.LogInformation("DEV mail for {Email}: {Title} - {Body}", to, title, body); return; }
            throw new InvalidOperationException("Production SMTP is not configured.");
        }
        using var smtp = new SmtpClient(config["Email:Host"], config.GetValue("Email:Port",587))
        {
            EnableSsl = config.GetValue("Email:EnableSsl", true),
            Credentials = new NetworkCredential(config["Email:User"],config["Email:Password"])
        };
        using var msg = new MailMessage(config["Email:From"]!, to, title, body);
        await smtp.SendMailAsync(msg);
    }
}
public sealed class TokenService(IDataProtectionProvider protection)
{
    private readonly ITimeLimitedDataProtector _email = protection.CreateProtector("member-email-verify-v1").ToTimeLimitedDataProtector();
    private readonly ITimeLimitedDataProtector _reset = protection.CreateProtector("member-password-reset-v1").ToTimeLimitedDataProtector();
    public string ForEmail(int memberId) => _email.Protect(memberId.ToString(), TimeSpan.FromHours(24));
    public string ForReset(int memberId) => _reset.Protect(memberId.ToString(), TimeSpan.FromMinutes(30));
    public bool TryEmail(string token, out int memberId) => Parse(_email,token,out memberId);
    public bool TryReset(string token, out int memberId) => Parse(_reset,token,out memberId);
    private static bool Parse(ITimeLimitedDataProtector protector, string token, out int id)
    {
        id = 0;
        try { return int.TryParse(protector.Unprotect(token),out id) && id > 0; }
        catch (CryptographicException) { return false; }
        catch (FormatException) { return false; }
    }
}
