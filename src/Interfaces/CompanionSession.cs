// <copyright file="CompanionSession.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// The session of an account on a game server.
/// </summary>
/// <param name="Character">The character in the game world; <c>null</c>, while there is none, e.g. at the character selection.</param>
public sealed record CompanionSession(CompanionCharacter? Character);
