// <copyright file="CashShopController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.API;

using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// The public API to show and grant the cash shop coins of accounts, e.g. for a payment provider.
/// </summary>
[ApiController]
[Route("api/accounts/{loginName}/cash-shop")]
[Authorize(AuthenticationSchemes = ApiKeyAuthenticationDefaults.ApiSchemes, Policy = AdminPolicies.AuthenticatedCashShop)]
public class CashShopController : ControllerBase
{
    private readonly CashShopCoinService _coinService;
    private readonly AdminOperationExecutor _executor;
    private readonly ILogger<CashShopController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CashShopController"/> class.
    /// </summary>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="gameConfigurationSource">The game configuration source.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="executor">The shared audit executor.</param>
    public CashShopController(
        IPersistenceContextProvider persistenceContextProvider,
        IDataSource<GameConfiguration> gameConfigurationSource,
        ILogger<CashShopController> logger,
        AdminOperationExecutor executor)
    {
        this._coinService = new CashShopCoinService(persistenceContextProvider, gameConfigurationSource);
        this._logger = logger;
        this._executor = executor;
    }

    /// <summary>
    /// Gets the cash shop coins of an account, with its latest grants.
    /// </summary>
    /// <param name="loginName">The login name of the account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The coins of the account; 404, if the account doesn't exist.</returns>
    [HttpGet]
    public async Task<IActionResult> GetAsync(string loginName, CancellationToken cancellationToken)
    {
        var summary = await this._coinService.GetSummaryAsync(loginName, cancellationToken).ConfigureAwait(false);
        return summary is null ? this.NotFound() : this.Ok(summary);
    }

    /// <summary>
    /// Grants cash shop coins to an account. The game server applies them the next time the player opens the cash shop.
    /// </summary>
    /// <param name="loginName">The login name of the account.</param>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// 201 with the created grant;
    /// 200 with the existing grant, if the account already got a grant with the same reference;
    /// 400, if the request is invalid;
    /// 404, if the account doesn't exist;
    /// 409, if another account already got a grant with the same reference.
    /// </returns>
    [HttpPost("grants")]
    public async Task<IActionResult> GrantAsync(string loginName, [FromBody] CashShopCoinGrantRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount is null or 0)
        {
            this.ModelState.AddModelError(nameof(request.Amount), "The amount must not be zero.");
        }

        if (request.CoinType is not { } requestedCoinType || !Enum.IsDefined(requestedCoinType))
        {
            this.ModelState.AddModelError(nameof(request.CoinType), "The coin type is unknown.");
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(new ValidationProblemDetails(this.ModelState));
        }

        var amount = request.Amount!.Value;
        var coinType = request.CoinType!.Value;

        var clientName = this.User.Identity?.Name;
        var result = await this._executor.ExecuteAsync(
            AdminRoles.CashShop,
            "cashshop_grant",
            new { loginName, coinType = coinType.ToString(), amount, request.Reason, request.Reference },
            async actor =>
            {
                var (grantStatus, createdGrant) = await this._coinService.GrantAsync(loginName, coinType, amount, request.Reason, request.Reference, actor.Name, cancellationToken).ConfigureAwait(false);
                return new { Status = grantStatus, Grant = createdGrant };
            },
            cancellationToken,
            value => value.Status is CashShopCoinGrantStatus.Created or CashShopCoinGrantStatus.AlreadyGranted).ConfigureAwait(false);
        var status = result.Status;
        var grant = result.Grant;
        switch (status)
        {
            case CashShopCoinGrantStatus.Created:
                this._logger.LogInformation("API client {Client} granted {Amount} {CoinType} to account {LoginName}, reference {Reference}.", clientName, amount, coinType, loginName, request.Reference);
                return this.StatusCode(StatusCodes.Status201Created, grant);
            case CashShopCoinGrantStatus.AlreadyGranted:
                return this.Ok(grant);
            case CashShopCoinGrantStatus.AccountNotFound:
                return this.NotFound();
            default:
                return this.Conflict();
        }
    }

    /// <summary>
    /// Gifts a package of the in-game cash shop to the gift tab of the account (MU Volta, e.g. the website's referral
    /// milestone items). Created: 201; the same reference again: 200; unknown account: 404 with a body (an empty 404
    /// means the route doesn't exist); unknown package or price option: 422; reference of another account: 409.
    /// </summary>
    /// <param name="loginName">The login name of the account.</param>
    /// <param name="request">The gift.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result.</returns>
    [HttpPost("gifts")]
    public async Task<IActionResult> GiftItemAsync(string loginName, [FromBody] CashShopItemGiftRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reference))
        {
            this.ModelState.AddModelError(nameof(request.Reference), "A reference is required.");
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(new ValidationProblemDetails(this.ModelState));
        }

        var clientName = this.User.Identity?.Name;
        var result = await this._executor.ExecuteAsync(
            AdminRoles.CashShop,
            "cashshop_gift",
            new { loginName, request.PackageSequence, request.PriceSequence, request.Reason, request.Reference },
            async actor =>
            {
                var (giftStatus, record) = await this._coinService.GiftItemAsync(loginName, request.PackageSequence, request.PriceSequence, request.SenderName, request.Message, request.Reason, request.Reference!, actor.Name, cancellationToken).ConfigureAwait(false);
                return new { Status = giftStatus, Record = record };
            },
            cancellationToken,
            value => value.Status is CashShopCoinGrantStatus.Created or CashShopCoinGrantStatus.AlreadyGranted).ConfigureAwait(false);
        switch (result.Status)
        {
            case CashShopCoinGrantStatus.Created:
                this._logger.LogInformation("API client {Client} gifted the cash shop package {PackageSequence} (price {PriceSequence}) to account {LoginName}, reference {Reference}.", clientName, request.PackageSequence, request.PriceSequence, loginName, request.Reference);
                return this.StatusCode(StatusCodes.Status201Created, result.Record);
            case CashShopCoinGrantStatus.AlreadyGranted:
                return this.Ok(result.Record);
            case CashShopCoinGrantStatus.AccountNotFound:
                return this.NotFound(new { error = "account not found" });
            case CashShopCoinGrantStatus.PackageNotFound:
                return this.UnprocessableEntity(new { error = "package or price option not found" });
            default:
                return this.Conflict();
        }
    }
}
