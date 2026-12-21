// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Core.Cryptography;

using Microsoft.Extensions.Options;

namespace LumaCore.Core.Tests.Cryptography;

public partial class Pbkdf2PasswordHasherTests
{
	/// <summary>
	/// Uses the production minimum so test-created hashers obey the same validated policy.
	/// </summary>
	private const int TestIterations = PasswordHashingOptions.MinAllowedIterations;

	private const string TestPassword = "correct horse battery staple";

	private static readonly Lazy<string> CachedHash = new(
		() => CreateHasher().Hash(TestPassword.AsSpan()),
		isThreadSafe: true);

	private static Pbkdf2PasswordHasher CreateHasher(int iterations = TestIterations)
	{
		return new Pbkdf2PasswordHasher(new PasswordHashingOptions { Iterations = iterations });
	}

#pragma warning disable CA1859 // Use concrete types when possible for improved performance
	private static IOptions<PasswordHashingOptions> Wrap(PasswordHashingOptions? options)
#pragma warning restore CA1859
	{
		return new TestOptionsWrapper(options);
	}

	private sealed class TestOptionsWrapper(PasswordHashingOptions? value) : IOptions<PasswordHashingOptions>
	{
		public PasswordHashingOptions Value { get; } = value!;
	}
}
