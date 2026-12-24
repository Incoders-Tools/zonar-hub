using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.PublicTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;

namespace ZonarHub.Application.Features.PublicRegistrations;

/// <summary>
/// Finds the players a public registration form may pick for a showcase tournament (S2 of registration-experience).
/// </summary>
/// <param name="Q">Text to find in first name, last name or display name, ignoring case and accents.</param>
public sealed record SearchPublicPlayersQuery(string Slug, string? Q) : IRequest<Result<PublicPlayerSearchResponse>>;

/// <summary>Limits of the public player search.</summary>
public static class PublicPlayerSearch
{
    /// <summary>Fewest characters of the trimmed text.</summary>
    public const int MinLength = 3;

    /// <summary>Most players returned.</summary>
    public const int MaxResults = 8;
}

/// <remarks>
/// Order: showcase tournament (<see cref="PublicTournamentErrors.NotFound"/>), then the text
/// (<see cref="PublicRegistrationErrors.SearchTooShort"/>). Only the active, approved players of the tournament's
/// organization are searched (<see cref="IPlayerRepository.SearchApprovedAsync"/>), so players pending approval, rejected or
/// inactive players and players of other organizations are never returned. Each one carries only its id, display name,
/// club, category name, gender key, whether it holds a pending, confirmed or waitlisted registration in the tournament
/// (<c>alreadyRegistered</c>) and its masked email (<see cref="MaskEmail"/>), never the full email.
/// </remarks>
public sealed class SearchPublicPlayersHandler : IRequestHandler<SearchPublicPlayersQuery, Result<PublicPlayerSearchResponse>>
{
    private readonly PublicRegistrationScope _scope;
    private readonly IPlayerRepository _players;
    private readonly ITournamentRegistrationRepository _registrations;
    private readonly IGenderRepository _genders;
    private readonly ICategoryRepository _categories;

    public SearchPublicPlayersHandler(
        IPublicTournamentReadRepository showcase,
        ITournamentAdminRepository tournaments,
        IPlayerRepository players,
        ITournamentRegistrationRepository registrations,
        IGenderRepository genders,
        ICategoryRepository categories)
    {
        _scope = new PublicRegistrationScope(showcase, tournaments);
        _players = players;
        _registrations = registrations;
        _genders = genders;
        _categories = categories;
    }

    public async Task<Result<PublicPlayerSearchResponse>> Handle(SearchPublicPlayersQuery request, CancellationToken cancellationToken)
    {
        var loaded = await _scope.LoadAsync(request.Slug, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<PublicPlayerSearchResponse>(loaded.Error);

        var text = request.Q?.Trim() ?? string.Empty;
        if (text.Length < PublicPlayerSearch.MinLength)
            return Result.Failure<PublicPlayerSearchResponse>(PublicRegistrationErrors.SearchTooShort);

        var found = await _players.SearchApprovedAsync(
            new OrganizationId(loaded.Value.OrganizationId), text, PublicPlayerSearch.MaxResults, cancellationToken);
        if (found.Count == 0)
            return Result.Success(new PublicPlayerSearchResponse([]));

        var registered = (await _registrations.ListByTournamentAsync(loaded.Value.Id, null, cancellationToken))
            .Where(d => d.Registration.IsActive)
            .SelectMany(d => d.Registration.Participants.Select(p => p.PlayerId))
            .ToHashSet();
        var genders = (await _genders.GetAllAsync(cancellationToken)).ToDictionary(g => g.Id, g => g.Key);
        var categories = (await _categories.GetAllAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.Name);
        return Result.Success(new PublicPlayerSearchResponse(found
            .Select(p => new PublicPlayerResponse(
                p.Id.Value,
                p.DisplayName,
                p.Club,
                p.CategoryId is { } category ? categories.GetValueOrDefault(category) : null,
                p.GenderId is { } gender ? genders.GetValueOrDefault(gender) : null,
                registered.Contains(p.Id),
                MaskEmail(p.Email)))
            .ToList()));
    }

    /// <summary>
    /// The first character of the (normalized) email, <c>•••</c> and <c>@domain</c>: <c>a•••@club.test</c>;
    /// null without an email.
    /// </summary>
    internal static string? MaskEmail(string? email)
    {
        var normalized = Player.NormalizeEmail(email);
        var at = normalized?.LastIndexOf('@') ?? -1;
        return normalized is null || at < 1 ? null : $"{normalized[0]}•••{normalized[at..]}";
    }
}
