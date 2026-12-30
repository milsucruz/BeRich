using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace BeRich.IntegrationTests.Auth;

/// <summary>
/// Computes the code an authenticator app would show for a key (RFC 6238: 30-second steps,
/// 6 digits, HMAC-SHA1), so the tests act like the user's phone.
/// </summary>
public static class Totp
{
    private const string _base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Code(string base32Key, DateTimeOffset at)
    {
        byte[] key = Base32Decode(base32Key);
        byte[] counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, at.ToUnixTimeSeconds() / 30);

#pragma warning disable CA5350 // RFC 6238 and every authenticator app use HMAC-SHA1.
        byte[] hash = HMACSHA1.HashData(key, counter);
#pragma warning restore CA5350

        int offset = hash[^1] & 0x0F;
        int binary = ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>A code that is surely wrong: the right one with its last digit changed.</summary>
    public static string WrongCode(string base32Key, DateTimeOffset at)
    {
        string code = Code(base32Key, at);
        char last = (char)('0' + ((code[^1] - '0' + 1) % 10));
        return string.Concat(code.AsSpan(0, 5), new ReadOnlySpan<char>(in last));
    }

    private static byte[] Base32Decode(string input)
    {
        string clean = input.Replace(" ", string.Empty, StringComparison.Ordinal).TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0;
        int bits = 0;
        foreach (char character in clean)
        {
            int value = _base32Alphabet.IndexOf(character, StringComparison.Ordinal);
            if (value < 0)
            {
                throw new FormatException($"Not a base32 character: {character}");
            }

            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                output.Add((byte)((buffer >> bits) & 0xFF));
            }
        }

        return [.. output];
    }
}
