// <copyright file="CompanionAccount.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using MUnique.OpenMU.Interfaces;

/// <summary>
/// The characters of an account, as its player sees them in a companion app.
/// </summary>
/// <param name="IsBusy">
/// A value indicating whether the account is logged in without a character in the game world, e.g. at the character
/// selection. Points can't be assigned then.
/// </param>
/// <param name="Characters">The characters, ordered by their slot.</param>
public sealed record CompanionAccount(bool IsBusy, IReadOnlyList<CompanionCharacter> Characters);
