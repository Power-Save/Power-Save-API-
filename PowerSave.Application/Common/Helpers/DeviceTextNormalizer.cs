using System;

namespace PowerSave.Application.Common.Helpers;

/// <summary>
/// Shared normalization helper for device catalog text fields (strips invisible
/// Unicode bidirectional / zero-width characters and normalizes whitespace).
/// </summary>
public static class DeviceTextNormalizer
{
    private static readonly char[] InvisibleCharacters = { '\u200E', '\u200F', '\u200B', '\u200C', '\u200D', '\uFEFF' };

    public static string CleanRequired(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return StripInvisibleCharacters(value).Trim();
    }

    public static string? CleanOptional(string? value)
    {
        var cleaned = CleanRequired(value);
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static string StripInvisibleCharacters(string input)
    {
        if (input.IndexOfAny(InvisibleCharacters) < 0)
        {
            return input;
        }

        var buffer = new char[input.Length];
        int length = 0;

        foreach (char ch in input)
        {
            if (Array.IndexOf(InvisibleCharacters, ch) < 0)
            {
                buffer[length++] = ch;
            }
        }

        return new string(buffer, 0, length);
    }
}
