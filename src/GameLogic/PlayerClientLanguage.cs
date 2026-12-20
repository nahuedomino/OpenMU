// <copyright file="PlayerClientLanguage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

/// <summary>
/// MU Volta: the language of the player's game client, which the client sends (C1 FB 10) when a character enters the
/// game and when the player changes it. Server texts which are localized by <see cref="Player.Culture"/> follow it.
/// </summary>
public static class PlayerClientLanguage
{
    /// <summary>
    /// Sets the culture of the player to the two-letter ISO 639-1 code which the client sent.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="isoCode">The code, e.g. "en" or "es": two lowercase ASCII letters.</param>
    /// <returns><c>true</c>, if the code was valid and the culture is set.</returns>
    public static bool TrySetClientLanguage(this Player player, ReadOnlySpan<byte> isoCode)
    {
        if (!TryGetCulture(isoCode, out var culture))
        {
            return false;
        }

        player.Culture = culture;
        return true;
    }

    /// <summary>
    /// Gets the culture of a two-letter ISO 639-1 code.
    /// </summary>
    /// <param name="isoCode">The code: two lowercase ASCII letters.</param>
    /// <param name="culture">The neutral culture of the code.</param>
    /// <returns><c>true</c>, if the code is a known language.</returns>
    public static bool TryGetCulture(ReadOnlySpan<byte> isoCode, [NotNullWhen(true)] out CultureInfo? culture)
    {
        culture = null;
        if (isoCode.Length != 2 || !char.IsAsciiLetterLower((char)isoCode[0]) || !char.IsAsciiLetterLower((char)isoCode[1]))
        {
            return false;
        }

        try
        {
            var found = CultureInfo.GetCultureInfo(new string([(char)isoCode[0], (char)isoCode[1]]));
            if (found.TwoLetterISOLanguageName != found.Name || found.ThreeLetterISOLanguageName.Length != 3)
            {
                return false;
            }

            culture = found;
            return true;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }
}
