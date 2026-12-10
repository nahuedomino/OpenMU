// <copyright file="ItemOptionLevelSelector.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Selects the level of a randomly added item option (+4, +8, +12 ...), where lower levels are more likely.
/// </summary>
public static class ItemOptionLevelSelector
{
    /// <summary>
    /// The default weights of the option levels 1, 2, 3, 4 ... (+4 60%, +8 30%, +12 10%).
    /// Levels beyond the list get the weight of its last entry.
    /// </summary>
    public static readonly IReadOnlyList<int> DefaultWeights = [60, 30, 10];

    /// <summary>
    /// Selects one of the <paramref name="levels"/>, weighted by <paramref name="weights"/>.
    /// </summary>
    /// <param name="randomizer">The randomizer.</param>
    /// <param name="levels">The possible levels, starting at 1.</param>
    /// <param name="weights">The weights of the levels 1, 2, 3 ...; <see cref="DefaultWeights"/> if <c>null</c>.
    /// Levels beyond the list get the weight of its last entry.</param>
    /// <returns>The selected level, or 0 if there is none.</returns>
    public static int Select(IRandomizer randomizer, IEnumerable<int> levels, IReadOnlyList<int>? weights = null)
    {
        weights = weights is { Count: > 0 } ? weights : DefaultWeights;
        var candidates = levels.Where(l => l > 0).Distinct().OrderBy(l => l).ToList();
        if (candidates.Count == 0)
        {
            return 0;
        }

        var total = candidates.Sum(l => GetWeight(weights, l));
        if (total <= 0)
        {
            return candidates[0];
        }

        var roll = randomizer.NextInt(0, total);
        foreach (var level in candidates)
        {
            roll -= GetWeight(weights, level);
            if (roll < 0)
            {
                return level;
            }
        }

        return candidates[^1];
    }

    private static int GetWeight(IReadOnlyList<int> weights, int level)
        => Math.Max(0, weights[Math.Min(level, weights.Count) - 1]);
}
