// <copyright file="MonsterSkillEffectAppliedTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel;
using System.Runtime.InteropServices;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that a monster's skill animation reports a success only when the skill's effect was applied.
/// The client shows the debuff (e.g. Ice of the Silver Valkyrie) on its own for a success, and only the
/// server's deactivation removes it again, so a success without an effect left the icon on forever.
/// </summary>
[TestFixture]
public class MonsterSkillEffectAppliedTest
{
    private const short IcedEffectNumber = 56;

    /// <summary>
    /// The first Ice hit applies the effect and reports a success.
    /// </summary>
    [Test]
    public async ValueTask SuccessWhenEffectIsAppliedAsync()
    {
        var (player, monster) = await CreateAsync(prevent: false).ConfigureAwait(false);

        await monster.AttackAsync(player).ConfigureAwait(false);

        Assert.That(player.MagicEffectList.ContainsEffect(IcedEffectNumber), Is.True);
        VerifyAnimation(player, monster, effectApplied: true, Times.Once());
        VerifyAnimation(player, monster, effectApplied: false, Times.Never());
    }

    /// <summary>
    /// A hit while the effect is still on doesn't apply it again, so it reports no success.
    /// </summary>
    [Test]
    public async ValueTask NoSuccessWhenEffectIsAlreadyActiveAsync()
    {
        var (player, monster) = await CreateAsync(prevent: false).ConfigureAwait(false);

        await monster.AttackAsync(player).ConfigureAwait(false);
        await monster.AttackAsync(player).ConfigureAwait(false);

        VerifyAnimation(player, monster, effectApplied: true, Times.Once());
        VerifyAnimation(player, monster, effectApplied: false, Times.Once());
    }

    /// <summary>
    /// A prevented hit applies nothing and reports no success.
    /// </summary>
    [Test]
    public async ValueTask NoSuccessWhenAttackIsPreventedAsync()
    {
        var (player, monster) = await CreateAsync(prevent: true).ConfigureAwait(false);

        await monster.AttackAsync(player).ConfigureAwait(false);

        Assert.That(player.MagicEffectList.ContainsEffect(IcedEffectNumber), Is.False);
        VerifyAnimation(player, monster, effectApplied: true, Times.Never());
    }

    private static void VerifyAnimation(Player player, Monster monster, bool effectApplied, Times times)
    {
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowSkillAnimationPlugIn>()!)
            .Verify(p => p.ShowSkillAnimationAsync(monster, player, It.IsAny<Skill>(), effectApplied), times);
    }

    private static async ValueTask<(Player Player, Monster Monster)> CreateAsync(bool prevent)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = player.GameContext;
        if (prevent)
        {
            gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IAttackPreventionPlugIn>(new PreventAll());
        }

        var mapDefinition = new BasicModel.GameMapDefinition { Number = 78, TerrainData = new byte[ushort.MaxValue + 3] };
        gameContext.Configuration.Maps.Add(mapDefinition);
        var map = new GameMap(mapDefinition, TimeSpan.FromMinutes(1), 8);
        player.Position = new Point(100, 100);
        player.SetCurrentMapSilently(map);

        // A unique id, because the attributes of monster definitions are cached by their id.
        var monsterDefinition = new BasicModel.MonsterDefinition { Id = Guid.NewGuid(), Designation = "Silver Valkyrie", AttackSkill = CreateIce() };
        monsterDefinition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1000 });
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = mapDefinition,
            X1 = 101,
            Y1 = 100,
            X2 = 101,
            Y2 = 100,
            Quantity = 1,
        };
        var monster = new Monster(
            spawnArea,
            monsterDefinition,
            map,
            NullDropGenerator.Instance,
            new Mock<INpcIntelligence>().Object,
            gameContext.PlugInManager,
            gameContext.PathFinderPool);
        monster.Initialize();
        await monster.AddObserverAsync(player).ConfigureAwait(false);
        return (player, monster);
    }

    private static BasicModel.Skill CreateIce()
    {
        static BasicModel.PowerUpDefinitionValue Constant(float value) => new() { ConstantValue = { Value = value } };
        var effect = new BasicModel.MagicEffectDefinition
        {
            Number = IcedEffectNumber,
            InformObservers = true,
            StopByDeath = true,
            // Long enough that the effect can't run out during a slow test run (the real one lasts 3 s).
            Duration = Constant(60),
        };
        effect.PowerUpDefinitions.Add(new BasicModel.PowerUpDefinition { TargetAttribute = Stats.IsIced, Boost = Constant(1) });
        return new BasicModel.Skill
        {
            Number = 7,
            ElementalModifierTarget = Stats.IceResistance,
            MagicEffectDef = effect,
        };
    }

    [Guid("8C1D4E2A-5B3F-4A61-9D07-E2F6A9B13C58")]
    private sealed class PreventAll : IAttackPreventionPlugIn
    {
        public void CheckAttack(IAttacker attacker, IAttackable defender, CancelEventArgs eventArgs) => eventArgs.Cancel = true;
    }
}
