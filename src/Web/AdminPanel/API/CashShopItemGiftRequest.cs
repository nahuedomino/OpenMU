// <copyright file="CashShopItemGiftRequest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.API;

using System.ComponentModel.DataAnnotations;

/// <summary>
/// The request to gift a package of the in-game cash shop to an account (MU Volta), e.g. a reward of the website.
/// </summary>
public class CashShopItemGiftRequest
{
    /// <summary>
    /// Gets or sets the package sequence of the cash shop script.
    /// </summary>
    public int PackageSequence { get; set; }

    /// <summary>
    /// Gets or sets the price sequence of the price option; 0, if the package has only one.
    /// </summary>
    public int PriceSequence { get; set; }

    /// <summary>
    /// Gets or sets the sender shown in the gift tab.
    /// </summary>
    [MaxLength(10)]
    public string? SenderName { get; set; }

    /// <summary>
    /// Gets or sets the gift message.
    /// </summary>
    [MaxLength(200)]
    public string? Message { get; set; }

    /// <summary>
    /// Gets or sets the reason, kept for the audit.
    /// </summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    /// <summary>
    /// Gets or sets the unique reference which makes the gift idempotent.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string? Reference { get; set; }
}
