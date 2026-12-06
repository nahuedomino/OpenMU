// <copyright file="AddStatChatCommandStaminaTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;

/// <summary>
/// MU Volta: "/add sta" adds vitality, which the client calls "Stamina".
/// </summary>
[TestFixture]
public class AddStatChatCommandStaminaTest
{
    /// <summary>
    /// "/add sta 5" adds 5 points of vitality, like "/add vit 5".
    /// </summary>
    /// <param name="statType">The stat name.</param>
    [TestCase("sta")]
    [TestCase("vit")]
    public async ValueTask StaAndVitAddVitalityAsync(string statType)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.LevelUpPoints = 10;
        var before = player.Attributes![Stats.BaseVitality];

        await new AddStatChatCommandPlugIn().HandleCommandAsync(player, $"/add {statType} 5").ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.BaseVitality], Is.EqualTo(before + 5));
        Assert.That(player.SelectedCharacter.LevelUpPoints, Is.EqualTo(5));
    }
}
