using System.Collections.Concurrent;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OrganicOption.Common.Contracts;
using OrganicOption.Shared.Exceptions;

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>
/// Access tokens as Keycloak writes them (roles in <c>realm_access</c>), signed with a key of the tests. The API checks them
/// with its real JWT setup; only the key and the issuer come from <c>Jwt</c> instead of from a running Keycloak.
/// </summary>
public static class TestTokens
{
    public const string Issuer = "organic-option-tests";
    public const string Secret = "only-for-the-integration-tests-0123456789-abcdefghij";

    public static string Create(Guid userId, string[] roles, string email = "someone@example.test", TimeSpan? age = null, string secret = Secret)
    {
        var start = DateTime.UtcNow - (age ?? TimeSpan.Zero);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer, Audience = "organic-option-api", IssuedAt = start, NotBefore = start, Expires = start.AddHours(1),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = userId.ToString(), ["preferred_username"] = email, ["email"] = email, ["email_verified"] = true,
                ["given_name"] = "Test", ["family_name"] = "Person", ["realm_access"] = new Dictionary<string, object> { ["roles"] = roles }
            }
        });
    }
}

/// <summary>Keycloak for the tests: users in memory. Everything the tests do not use says so instead of doing nothing.</summary>
public sealed class FakeIdentityProvider : IIdentityProvider
{
    private sealed record User(Guid Id, string Email, string? Password, List<string> Roles);
    private readonly ConcurrentDictionary<string, User> _users = new(StringComparer.OrdinalIgnoreCase);

    private User ById(Guid id) => _users.Values.First(u => u.Id == id);

    public Task<TokenResult> PasswordLoginAsync(string userName, string password, SignInClient signInClient, CancellationToken cancellationToken) =>
        _users.TryGetValue(userName, out var user) && user.Password == password
            ? Task.FromResult(new TokenResult(TestTokens.Create(user.Id, user.Roles.ToArray(), user.Email), "refresh", 3600, 7200, null))
            : throw new UnAuthorizedException("Wrong e-mail or password.");

    public Task<TokenResult> CodeLoginAsync(string userName, SignInClient signInClient, CancellationToken cancellationToken) =>
        _users.TryGetValue(userName, out var user)
            ? Task.FromResult(new TokenResult(TestTokens.Create(user.Id, user.Roles.ToArray(), user.Email), "refresh", 3600, 7200, null))
            : throw new UnAuthorizedException("Unknown user.");

    public Task<Guid?> FindUserByEmailAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(_users.TryGetValue(email, out var user) ? user.Id : (Guid?)null);

    public Task<Guid> CreateUserAsync(NewIdentityUser user, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var name = user.UserName ?? user.Email!;
        return _users.TryAdd(name, new User(id, user.Email ?? string.Empty, user.Password, new List<string>())) ? Task.FromResult(id)
            : throw new InvalidOperationException("This user exists already.");
    }

    public Task AddRealmRolesAsync(Guid userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken)
    {
        // The fixture makes its people directly in the database; they are not known here and get their roles with their token.
        _users.Values.FirstOrDefault(u => u.Id == userId)?.Roles.AddRange(roles);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> GetRealmRolesAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>(ById(userId).Roles);
    public Task SetAttributesAsync(Guid userId, IReadOnlyDictionary<string, string?> attributes, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken) => throw Unused();
    public Task LogoutAsync(string refreshToken, CancellationToken cancellationToken) => throw Unused();
    public Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken) => throw Unused();
    public Task<bool> DeleteUnfinishedUserAsync(string email, CancellationToken cancellationToken) => throw Unused();
    public Task UpdateUserAsync(Guid userId, string firstName, string lastName, CancellationToken cancellationToken) => throw Unused();
    public Task RemoveRealmRolesAsync(Guid userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken) => throw Unused();
    public Task SendActionsEmailAsync(Guid userId, IReadOnlyList<string> actions, string? redirectUri, CancellationToken cancellationToken) => throw Unused();
    public Task SetEnabledAsync(Guid userId, bool enabled, CancellationToken cancellationToken) => throw Unused();
    public Task SetPasswordAsync(Guid userId, string password, bool temporary, CancellationToken cancellationToken)
    {
        var (name, user) = _users.First(u => u.Value.Id == userId);
        _users[name] = user with { Password = password };
        return Task.CompletedTask;
    }

    public Task SetEmailAsync(Guid userId, string email, CancellationToken cancellationToken)
    {
        var (name, user) = _users.First(u => u.Value.Id == userId);
        _users[name] = user with { Email = email };
        return Task.CompletedTask;
    }

    public Task SetEmailVerifiedAsync(Guid userId, CancellationToken cancellationToken) => throw Unused();
    public Task LogoutUserAsync(Guid userId, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task EndOtherSessionsAsync(Guid userId, string? currentSessionId, CancellationToken cancellationToken) => throw Unused();

    private static NotSupportedException Unused() => new("The fake identity provider has no such operation yet; add it when a test needs it.");
}
