// <copyright file="PlayerClientLanguageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Text;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests the language of the game client (MU Volta, C1 FB 10).
/// </summary>
[TestFixture]
public class PlayerClientLanguageTests
{
    /// <summary>
    /// Valid codes give their neutral culture.
    /// </summary>
    /// <param name="code">The code.</param>
    [TestCase("es")]
    [TestCase("en")]
    [TestCase("pt")]
    public void KnownCode(string code)
    {
        Assert.That(PlayerClientLanguage.TryGetCulture(Encoding.ASCII.GetBytes(code), out var culture), Is.True);
        Assert.That(culture!.Name, Is.EqualTo(code));
    }

    /// <summary>
    /// Anything else is ignored.
    /// </summary>
    /// <param name="code">The code.</param>
    [TestCase("")]
    [TestCase("e")]
    [TestCase("esp")]
    [TestCase("ES")]
    [TestCase("e1")]
    [TestCase("\0\0")]
    [TestCase("zz")]
    public void InvalidCode(string code)
    {
        Assert.That(PlayerClientLanguage.TryGetCulture(Encoding.ASCII.GetBytes(code), out var culture), Is.False);
        Assert.That(culture, Is.Null);
    }

    /// <summary>
    /// The player's culture follows the client.
    /// </summary>
    [Test]
    public async Task SetsThePlayersCultureAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        Assert.That(player.TrySetClientLanguage("es"u8), Is.True);
        Assert.That(player.Culture.TwoLetterISOLanguageName, Is.EqualTo("es"));
        Assert.That(player.TrySetClientLanguage("x"u8), Is.False);
        Assert.That(player.Culture.TwoLetterISOLanguageName, Is.EqualTo("es"));
    }
}
