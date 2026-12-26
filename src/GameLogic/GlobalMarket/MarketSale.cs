// <copyright file="MarketSale.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

/// <summary>
/// MU Volta: a sold listing whose payment still waits in the seller's collection box, for the collection's list of
/// what was sold to whom.
/// </summary>
/// <param name="ItemData">The serialized item of the listing.</param>
/// <param name="BuyerCharacterName">The character which bought it.</param>
/// <param name="Amounts">What is left to collect of the payment, per currency; zen has no item.</param>
public sealed record MarketSale(
    byte[] ItemData,
    string BuyerCharacterName,
    IReadOnlyList<(byte? Group, short? Number, long Amount)> Amounts);
