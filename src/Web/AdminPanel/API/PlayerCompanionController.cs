// <copyright file="PlayerCompanionController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.API;

using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>
/// The public API for a companion app or website of the players: their characters, live if they are in the game,
/// and assigning free level up points. The client has to authenticate the player, see <see cref="AccountLoginController"/>.
/// </summary>
/// <param name="operations">The operations.</param>
[ApiController]
[Route("api/companion/{loginName}/characters")]
[Authorize(AuthenticationSchemes = ApiKeyAuthenticationDefaults.ApiSchemes, Policy = AdminPolicies.AuthenticatedCompanion)]
public class PlayerCompanionController(PlayerCompanionOperations operations) : ControllerBase
{
    /// <summary>
    /// Gets the characters of an account.
    /// </summary>
    /// <param name="loginName">The login name of the account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The characters; 404, if the account doesn't exist.</returns>
    [HttpGet]
    public async Task<IActionResult> GetAsync(string loginName, CancellationToken cancellationToken)
        => await operations.GetAsync(loginName, cancellationToken).ConfigureAwait(false) is { } account
            ? this.Ok(account)
            : this.NotFound();

    /// <summary>
    /// Assigns free level up points to a stat of a character.
    /// </summary>
    /// <param name="loginName">The login name of the account.</param>
    /// <param name="characterName">The name of the character.</param>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// 200 with the outcome, which also tells if the game refused it;
    /// 400, if the request is invalid;
    /// 404, if the account has no such character.
    /// </returns>
    [HttpPost("{characterName}/stats")]
    public async Task<IActionResult> AssignStatAsync(string loginName, string characterName, [FromBody] CompanionStatRequest request, CancellationToken cancellationToken)
        => await operations.AssignStatAsync(loginName, characterName, request.Stat!.Value, (ushort)request.Amount, request.ExpectedValue, cancellationToken).ConfigureAwait(false) is { } result
            ? this.Ok(result)
            : this.NotFound();
}
