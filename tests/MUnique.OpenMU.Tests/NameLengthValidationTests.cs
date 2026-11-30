// <copyright file="NameLengthValidationTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel.DataAnnotations;
using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// Tests that the admin panel's form validation rejects names longer than the database column (10 characters),
/// instead of failing with a database error on save.
/// </summary>
[TestFixture]
public class NameLengthValidationTests
{
    /// <summary>
    /// Tests the character name length.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="valid">Whether the name is expected to be valid.</param>
    [TestCase("LarryCapij", true)]
    [TestCase("LarryCapij2", false)]
    public void CharacterNameIsAtMostTenCharacters(string name, bool valid)
    {
        var character = new Persistence.BasicModel.Character { Name = name };
        Assert.That(IsValid(character), Is.EqualTo(valid));
    }

    /// <summary>
    /// Tests the login name length.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="valid">Whether the name is expected to be valid.</param>
    [TestCase("testrodri", true)]
    [TestCase("testrodri12", false)]
    public void LoginNameIsAtMostTenCharacters(string name, bool valid)
    {
        var account = new Persistence.BasicModel.Account { LoginName = name, EMail = "a@b.c", PasswordHash = "x", SecurityCode = "1" };
        Assert.That(
            Validator.TryValidateProperty(account.LoginName, new ValidationContext(account) { MemberName = nameof(Account.LoginName) }, null),
            Is.EqualTo(valid));
    }

    private static bool IsValid(object obj)
        => Validator.TryValidateProperty(((Character)obj).Name, new ValidationContext(obj) { MemberName = nameof(Character.Name) }, null);
}
