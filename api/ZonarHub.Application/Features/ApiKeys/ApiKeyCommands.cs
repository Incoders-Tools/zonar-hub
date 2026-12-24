using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.ApiKeys;

/// <summary>Creates an API key of the organization and returns the full key once.</summary>
public sealed record CreateApiKeyCommand(Guid OrganizationId, CreateApiKeyBody Body) : IRequest<Result<CreatedApiKeyResponse>>;

/// <summary>Lists every key of the organization, active or revoked, without the keys themselves.</summary>
public sealed record ListApiKeysQuery(Guid OrganizationId) : IRequest<Result<ApiKeyListResponse>>;

/// <summary>Revokes a key of the organization; revoking a revoked key succeeds and keeps the first revocation time.</summary>
public sealed record RevokeApiKeyCommand(Guid OrganizationId, Guid ApiKeyId) : IRequest<Result>;

/// <remarks>
/// Order: organization access (<see cref="AdminTournamentErrors.Forbidden"/>), name, scopes, then the store's unique
/// active name (<see cref="ApiKeyErrors.NameTaken"/>). Nothing is written on a failure. Only the hash of the generated
/// key is stored.
/// </remarks>
public sealed class CreateApiKeyHandler : IRequestHandler<CreateApiKeyCommand, Result<CreatedApiKeyResponse>>
{
    internal const int NameMaxLength = 100;

    private readonly ICurrentUser _currentUser;
    private readonly TournamentOrganizationAccess _access;
    private readonly IApiKeyRepository _keys;
    private readonly IClock _clock;

    public CreateApiKeyHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IApiKeyRepository keys,
        IClock clock)
    {
        _currentUser = currentUser;
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _keys = keys;
        _clock = clock;
    }

    public async Task<Result<CreatedApiKeyResponse>> Handle(CreateApiKeyCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure<CreatedApiKeyResponse>(AdminTournamentErrors.Forbidden);

        var name = request.Body.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            return Result.Failure<CreatedApiKeyResponse>(ApiKeyErrors.NameRequired);
        if (name.Length > NameMaxLength)
            return Result.Failure<CreatedApiKeyResponse>(ApiKeyErrors.NameTooLong);

        var scopes = request.Body.Scopes;
        if (scopes is null || scopes.Count == 0)
            return Result.Failure<CreatedApiKeyResponse>(ApiKeyErrors.ScopesRequired);
        if (scopes.Any(scope => scope is null || !ApiKeyScopes.All.Contains(scope)))
            return Result.Failure<CreatedApiKeyResponse>(ApiKeyErrors.InvalidScope);

        var generated = ApiKeyToken.Generate();
        var record = new ApiKeyRecord(
            Guid.NewGuid(),
            request.OrganizationId,
            name,
            generated.Prefix,
            ApiKeyToken.Hash(generated.Key),
            scopes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList()!,
            _currentUser.UserId!.Value,
            _clock.UtcNow,
            null,
            null);

        var stored = await PersistenceWrites.TryAsync(() => _keys.AddAsync(record, cancellationToken));
        if (stored.IsFailure)
            return Result.Failure<CreatedApiKeyResponse>(stored.Error);

        var key = stored.Value;
        return Result.Success(new CreatedApiKeyResponse(
            key.Id, key.Name, key.Prefix, key.Scopes, key.CreatedAtUtc, key.LastUsedAtUtc, key.RevokedAtUtc, generated.Key));
    }
}

/// <remarks>Organization access first (<see cref="AdminTournamentErrors.Forbidden"/>).</remarks>
public sealed class ListApiKeysHandler : IRequestHandler<ListApiKeysQuery, Result<ApiKeyListResponse>>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly IUserRepository _users;
    private readonly IApiKeyRepository _keys;

    public ListApiKeysHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IApiKeyRepository keys)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _users = users;
        _keys = keys;
    }

    public async Task<Result<ApiKeyListResponse>> Handle(ListApiKeysQuery request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure<ApiKeyListResponse>(AdminTournamentErrors.Forbidden);

        var keys = await _keys.ListByOrganizationAsync(request.OrganizationId, cancellationToken);
        var creators = new Dictionary<Guid, string?>();
        foreach (var creatorId in keys.Select(key => key.CreatedByUserId).Distinct())
        {
            var creator = await _users.GetByIdAsync(new UserId(creatorId), cancellationToken);
            creators[creatorId] = creator is null ? null : string.IsNullOrWhiteSpace(creator.FullName) ? creator.Email : creator.FullName;
        }

        return Result.Success(new ApiKeyListResponse(keys
            .Select(key => new ApiKeyResponse(
                key.Id,
                key.Name,
                key.Prefix,
                key.Scopes,
                key.CreatedAtUtc,
                key.LastUsedAtUtc,
                key.RevokedAtUtc,
                creators[key.CreatedByUserId],
                key.CreatedByUserId))
            .ToList()));
    }
}

/// <remarks>
/// Organization access first (<see cref="AdminTournamentErrors.Forbidden"/>), then <see cref="ApiKeyErrors.NotFound"/>
/// for an unknown id or a key of another organization. A revoked key stops authenticating on its next call.
/// </remarks>
public sealed class RevokeApiKeyHandler : IRequestHandler<RevokeApiKeyCommand, Result>
{
    private readonly TournamentOrganizationAccess _access;
    private readonly IApiKeyRepository _keys;
    private readonly IClock _clock;

    public RevokeApiKeyHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IOrganizationRepository organizations,
        IApiKeyRepository keys,
        IClock clock)
    {
        _access = new TournamentOrganizationAccess(currentUser, users, organizations);
        _keys = keys;
        _clock = clock;
    }

    public async Task<Result> Handle(RevokeApiKeyCommand request, CancellationToken cancellationToken)
    {
        if (!await _access.CanAccessAsync(request.OrganizationId, cancellationToken))
            return Result.Failure(AdminTournamentErrors.Forbidden);

        var revoked = await _keys.RevokeAsync(request.OrganizationId, request.ApiKeyId, _clock.UtcNow, cancellationToken);
        return revoked is null ? Result.Failure(ApiKeyErrors.NotFound) : Result.Success();
    }
}
