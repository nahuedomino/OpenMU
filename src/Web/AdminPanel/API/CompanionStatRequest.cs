// <copyright file="CompanionStatRequest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.API;

using System.ComponentModel.DataAnnotations;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// The request to assign free level up points to a stat.
/// </summary>
public class CompanionStatRequest
{
    /// <summary>
    /// Gets or sets the stat.
    /// </summary>
    [Required]
    public CompanionStat? Stat { get; set; }

    /// <summary>
    /// Gets or sets the amount of points.
    /// </summary>
    [Range(1, ushort.MaxValue)]
    public int Amount { get; set; }

    /// <summary>
    /// Gets or sets the value of the stat which the player saw. When it's set, a repeated request is refused instead of assigned twice.
    /// </summary>
    public int? ExpectedValue { get; set; }
}
