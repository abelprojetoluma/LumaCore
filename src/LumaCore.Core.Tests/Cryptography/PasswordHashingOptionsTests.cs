// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.ComponentModel.DataAnnotations;

using LumaCore.Core.Cryptography;

using Xunit;

namespace LumaCore.Core.Tests.Cryptography;

/// <summary>
/// Unit tests for <see cref="PasswordHashingOptions"/>.
/// </summary>
[Trait("Category", "Cryptography")]
public sealed class PasswordHashingOptionsTests
{
	#region Iterations

	[Fact]
	public void Iterations_Default_EqualsDocumentedDefault()
	{
		var options = new PasswordHashingOptions();
		Assert.Equal(PasswordHashingOptions.DefaultIterations, options.Iterations);
		Assert.Equal(600_000, PasswordHashingOptions.DefaultIterations);
	}

	#endregion

	#region SectionName

	[Fact]
	public void SectionName_HasExpectedValue()
	{
		Assert.Equal("PasswordHashing", PasswordHashingOptions.SectionName);
	}

	#endregion

	#region Validate()

	[Fact]
	public void Validate_Iterations_WhenDefault_Succeeds()
	{
		var options = new PasswordHashingOptions();
		var context = new ValidationContext(options);
		List<ValidationResult> results = [.. options.Validate(context)];
		Assert.Empty(results);
	}

	/// <summary>Verifies that the current minimum permitted iteration count passes validation.</summary>
	[Fact]
	public void Validate_Iterations_WhenAtMinimum_Succeeds()
	{
		var options = new PasswordHashingOptions
		{
			Iterations = PasswordHashingOptions.MinAllowedIterations
		};
		var context = new ValidationContext(options);
		List<ValidationResult> results = [.. options.Validate(context)];
		Assert.Empty(results);
	}

	[Fact]
	public void Validate_Iterations_WhenAtMaximum_Succeeds()
	{
		var options = new PasswordHashingOptions { Iterations = PasswordHashingOptions.MaxAllowedIterations };
		var context = new ValidationContext(options);
		List<ValidationResult> results = [.. options.Validate(context)];
		Assert.Empty(results);
	}

	[Fact]
	public void Validate_Iterations_WhenBelowMinimum_Fails()
	{
		int invalidIterations = PasswordHashingOptions.MinAllowedIterations - 1;
		var options = new PasswordHashingOptions { Iterations = invalidIterations };
		var context = new ValidationContext(options);
		List<ValidationResult> results = [.. options.Validate(context)];

		ValidationResult result = Assert.Single(results);
		Assert.Equal(
			$"Iterations must be between {PasswordHashingOptions.MinAllowedIterations} and {PasswordHashingOptions.MaxAllowedIterations}, but was {invalidIterations}.",
			result.ErrorMessage);
		Assert.Equal("Iterations", Assert.Single(result.MemberNames));
	}

	[Fact]
	public void Validate_Iterations_WhenAboveMaximum_Fails()
	{
		int invalidIterations = PasswordHashingOptions.MaxAllowedIterations + 1;
		var options = new PasswordHashingOptions { Iterations = invalidIterations };
		var context = new ValidationContext(options);
		List<ValidationResult> results = [.. options.Validate(context)];

		ValidationResult result = Assert.Single(results);
		Assert.Equal(
			$"Iterations must be between {PasswordHashingOptions.MinAllowedIterations} and {PasswordHashingOptions.MaxAllowedIterations}, but was {invalidIterations}.",
			result.ErrorMessage);
		Assert.Equal("Iterations", Assert.Single(result.MemberNames));
	}

	#endregion

	#region ThrowIfInvalid()

	[Fact]
	public void ThrowIfInvalid_WhenValid_DoesNotThrow()
	{
		var options = new PasswordHashingOptions();
		options.ThrowIfInvalid();
	}

	[Fact]
	public void ThrowIfInvalid_WhenInvalid_ThrowsValidationException()
	{
		var options = new PasswordHashingOptions { Iterations = 1 };
		Assert.Throws<ValidationException>(() => options.ThrowIfInvalid());
	}

	#endregion
}
