// <copyright file="MuVoltaPlaytestFixesTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;
using MUnique.OpenMU.GameServer.RemoteView.Inventory;
using MUnique.OpenMU.Network.Packets;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the MU Volta fixes of the 2026-12-10 playtest: option level odds, item moves from an unknown storage and
/// the code which deletes a character.
/// </summary>
[TestFixture]
public class MuVoltaPlaytestFixesTest
{
    /// <summary>
    /// Option levels drop with +4 60%, +8 30% and +12 10%.
    /// </summary>
    /// <param name="roll">The random roll out of 100.</param>
    /// <param name="expectedLevel">The expected option level.</param>
    [TestCase(0, 1)]
    [TestCase(59, 1)]
    [TestCase(60, 2)]
    [TestCase(89, 2)]
    [TestCase(90, 3)]
    [TestCase(99, 3)]
    public void OptionLevelsAreWeighted(int roll, int expectedLevel)
    {
        var randomizer = new Mock<IRandomizer>();
        randomizer.Setup(r => r.NextInt(0, 100)).Returns(roll);

        Assert.That(ItemOptionLevelSelector.Select(randomizer.Object, [3, 1, 2, 2]), Is.EqualTo(expectedLevel));
    }

    /// <summary>
    /// A lower maximum option level keeps the proportions of the remaining levels (+4 60 : +8 30).
    /// </summary>
    [Test]
    public void OptionLevelsBelowTheMaximumKeepTheirWeights()
    {
        var randomizer = new Mock<IRandomizer>();
        randomizer.Setup(r => r.NextInt(0, 90)).Returns(60);

        Assert.That(ItemOptionLevelSelector.Select(randomizer.Object, [1, 2]), Is.EqualTo(2));
    }

    /// <summary>
    /// Without option levels, there is none (e.g. luck).
    /// </summary>
    [Test]
    public void NoOptionLevelGivesZero()
        => Assert.That(ItemOptionLevelSelector.Select(new Mock<IRandomizer>().Object, []), Is.EqualTo(0));

    /// <summary>
    /// A client sends storage 255 for an item whose source it lost; that is no storage, instead of an exception.
    /// </summary>
    [Test]
    public void UnknownStorageConvertsToNull()
    {
        Assert.That(((ItemStorageKind)255).ConvertOrNull(), Is.Null);
        Assert.That(ItemStorageKind.Inventory.ConvertOrNull(), Is.EqualTo(Storages.Inventory));
    }

    /// <summary>
    /// The password deletes a character, also when the account has a security code; so does the security code.
    /// </summary>
    /// <param name="securityCode">The security code of the account.</param>
    /// <param name="entered">The entered code.</param>
    /// <param name="expected">The expected result.</param>
    [TestCase(null, "secret1", true)]
    [TestCase(null, "wrong12", false)]
    [TestCase("", "secret1", true)]
    [TestCase("1234567", "secret1", true)]
    [TestCase("1234567", "1234567", true)]
    [TestCase("1234567", "wrong12", false)]
    [TestCase("1234567", "", false)]
    public void PasswordOrSecurityCodeDeletesACharacter(string? securityCode, string entered, bool expected)
    {
        var account = new BasicModel.Account
        {
            SecurityCode = securityCode!,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("secret1"),
        };

        Assert.That(DeleteCharacterAction.IsSecurityCodeCorrect(account, entered), Is.EqualTo(expected));
    }
}
