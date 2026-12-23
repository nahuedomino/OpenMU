// <copyright file="BaseDamagePvmBonusTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests the base damage bonus which only counts against monsters (the PvM-only Scrolls of Wrath and Wizardry).
/// </summary>
[TestFixture]
public class BaseDamagePvmBonusTest
{
    /// <summary>
    /// The physical bonus applies to physical hits only.
    /// </summary>
    [Test]
    public void PhysicalBonusForPhysicalHits()
    {
        var attacker = CreateAttacker(physical: 30, wizardry: 0, wizardryIncrease: 1);
        Assert.That(attacker.GetBaseDmgPvmBonus(DamageType.Physical), Is.EqualTo(30));
        Assert.That(attacker.GetBaseDmgPvmBonus(DamageType.Wizardry), Is.EqualTo(0));
    }

    /// <summary>
    /// The wizardry bonus applies to wizardry hits only and is raised by the staff's wizardry increase, like the scroll's normal bonus.
    /// </summary>
    [Test]
    public void WizardryBonusForWizardryHitsWithStaffIncrease()
    {
        var attacker = CreateAttacker(physical: 0, wizardry: 30, wizardryIncrease: 1.5f);
        Assert.That(attacker.GetBaseDmgPvmBonus(DamageType.Wizardry), Is.EqualTo(45));
        Assert.That(attacker.GetBaseDmgPvmBonus(DamageType.Physical), Is.EqualTo(0));
        Assert.That(attacker.GetBaseDmgPvmBonus(DamageType.Curse), Is.EqualTo(0));
    }

    private static IAttacker CreateAttacker(float physical, float wizardry, float wizardryIncrease)
    {
        var attributes = new Mock<IAttributeSystem>();
        attributes.Setup(a => a[Stats.PhysicalBaseDmgPvm]).Returns(physical);
        attributes.Setup(a => a[Stats.WizardryBaseDmgPvm]).Returns(wizardry);
        attributes.Setup(a => a[Stats.WizardryAttackDamageIncrease]).Returns(wizardryIncrease);
        var attacker = new Mock<IAttacker>();
        attacker.Setup(a => a.Attributes).Returns(attributes.Object);
        return attacker.Object;
    }
}
