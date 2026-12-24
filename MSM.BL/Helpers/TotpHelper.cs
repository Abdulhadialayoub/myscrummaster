using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using MSM.BL.Options;

namespace MSM.BL.Helpers;

public static class TotpHelper
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const string RecoveryAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const string EncryptedPrefix = "v1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public static string GenerateSecretBase32(int byteLength = 20)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return Base32Encode(bytes);
    }

    public static string BuildOtpAuthUri(string issuer, string email, string base32Secret)
    {
        var escapedIssuer = Uri.EscapeDataString(issuer.Trim());
        var label = Uri.EscapeDataString($"{issuer.Trim()}:{email.Trim().ToLowerInvariant()}");
        return $"otpauth://totp/{label}?secret={base32Secret}&issuer={escapedIssuer}&algorithm=SHA1&digits=6&period=30";
    }

    public static string ComputeCode(
        string base32Secret,
        DateTime utcNow,
        int timeStepSeconds = 30,
        int digits = 6)
    {
        if (!TryBase32Decode(base32Secret, out var secretBytes) || secretBytes.Length == 0)
            return string.Empty;

        var unixSeconds = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var step = unixSeconds / timeStepSeconds;
        return ComputeCodeForStep(secretBytes, step, digits);
    }

    public static bool VerifyCode(
        string base32Secret,
        string inputCode,
        DateTime utcNow,
        int allowedDriftSteps = 1,
        int timeStepSeconds = 30,
        int digits = 6)
        => TryVerifyCode(base32Secret, inputCode, utcNow, out _, allowedDriftSteps, timeStepSeconds, digits);

    public static bool TryVerifyCode(
        string base32Secret,
        string inputCode,
        DateTime utcNow,
        out long matchedStep,
        int allowedDriftSteps = 1,
        int timeStepSeconds = 30,
        int digits = 6)
    {
        matchedStep = 0;
        var normalized = new string(inputCode.Where(char.IsDigit).ToArray());
        if (normalized.Length != digits)
            return false;

        if (!TryBase32Decode(base32Secret, out var secretBytes) || secretBytes.Length == 0)
            return false;

        var unixSeconds = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var currentStep = unixSeconds / timeStepSeconds;
        var inputUtf8 = Encoding.ASCII.GetBytes(normalized);

        for (var offset = -allowedDriftSteps; offset <= allowedDriftSteps; offset++)
        {
            var candidateStep = currentStep + offset;
            var expected = ComputeCodeForStep(secretBytes, candidateStep, digits);
            var expectedUtf8 = Encoding.ASCII.GetBytes(expected);
            if (CryptographicOperations.FixedTimeEquals(inputUtf8, expectedUtf8))
            {
                matchedStep = candidateStep;
                return true;
            }
        }

        return false;
    }

    public static List<string> GenerateRecoveryCodes(int count = 8)
    {
        var codes = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var chars = new char[9];
            for (var j = 0; j < 9; j++)
            {
                if (j == 4)
                {
                    chars[j] = '-';
                    continue;
                }

                chars[j] = RecoveryAlphabet[RandomNumberGenerator.GetInt32(RecoveryAlphabet.Length)];
            }

            codes.Add(new string(chars));
        }

        return codes;
    }

    public static string NormalizeRecoveryCode(string code)
    {
        var sb = new StringBuilder(code.Length);
        foreach (var ch in code.Trim())
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(char.ToUpperInvariant(ch));
        }

        return sb.ToString();
    }

    public static string ProtectSecret(string plainText, string masterKey)
    {
        var keyBytes = DeriveAesKey(masterKey);
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(keyBytes, TagSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var combined = new byte[NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, combined, NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, combined, NonceSize + TagSize, cipherBytes.Length);

        return EncryptedPrefix + Convert.ToBase64String(combined);
    }

    /// <summary>Also reads values saved with the JWT signing key before a separate DataProtectionKey was set.</summary>
    public static bool TryUnprotectSecret(string? protectedValue, MsmOptions options, out string plainText)
        => TryUnprotectSecret(protectedValue, options.GetSecretEncryptionKey(), out plainText)
            || TryUnprotectSecret(protectedValue, options.JwtSigningKey, out plainText);

    public static bool TryUnprotectSecret(string? protectedValue, string masterKey, out string plainText)
    {
        plainText = string.Empty;
        if (string.IsNullOrWhiteSpace(protectedValue) || !protectedValue.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            return false;

        byte[] combined;
        try
        {
            combined = Convert.FromBase64String(protectedValue[EncryptedPrefix.Length..]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (combined.Length <= NonceSize + TagSize)
            return false;

        var nonce = combined.AsSpan(0, NonceSize);
        var tag = combined.AsSpan(NonceSize, TagSize);
        var cipher = combined.AsSpan(NonceSize + TagSize);
        var plainBytes = new byte[cipher.Length];

        try
        {
            var keyBytes = DeriveAesKey(masterKey);
            using var aes = new AesGcm(keyBytes, TagSize);
            aes.Decrypt(nonce, cipher, tag, plainBytes);
            plainText = Encoding.UTF8.GetString(plainBytes);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static byte[] DeriveAesKey(string masterKey)
        => SHA256.HashData(Encoding.UTF8.GetBytes($"msm-2fa-secret:{masterKey}"));

    private static string ComputeCodeForStep(byte[] secretBytes, long step, int digits)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);

        var hash = HMACSHA1.HashData(secretBytes, counter);
        var offset = hash[^1] & 0x0F;
        var binaryCode =
            ((hash[offset] & 0x7F) << 24)
            | ((hash[offset + 1] & 0xFF) << 16)
            | ((hash[offset + 2] & 0xFF) << 8)
            | (hash[offset + 3] & 0xFF);

        var mod = (int)Math.Pow(10, digits);
        var otp = binaryCode % mod;
        return otp.ToString(new string('0', digits));
    }

    private static string Base32Encode(byte[] data)
    {
        if (data.Length == 0)
            return string.Empty;

        var result = new StringBuilder((data.Length + 4) / 5 * 8);
        var buffer = (int)data[0];
        var next = 1;
        var bitsLeft = 8;

        while (bitsLeft > 0 || next < data.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < data.Length)
                {
                    buffer <<= 8;
                    buffer |= data[next++] & 0xFF;
                    bitsLeft += 8;
                }
                else
                {
                    var pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }

            var index = 0x1F & (buffer >> (bitsLeft - 5));
            bitsLeft -= 5;
            result.Append(Base32Alphabet[index]);
        }

        return result.ToString();
    }

    private static bool TryBase32Decode(string input, out byte[] output)
    {
        output = [];
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var cleaned = input
            .Trim()
            .TrimEnd('=')
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .ToUpperInvariant();

        if (cleaned.Length == 0)
            return false;

        var buffer = 0;
        var bitsLeft = 0;
        var result = new List<byte>(cleaned.Length * 5 / 8);

        foreach (var c in cleaned)
        {
            var val = Base32Alphabet.IndexOf(c);
            if (val < 0)
                return false;

            buffer = (buffer << 5) | val;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                result.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        output = result.ToArray();
        return true;
    }
}
