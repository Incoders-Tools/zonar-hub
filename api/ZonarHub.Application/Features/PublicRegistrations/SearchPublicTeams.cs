using MediatR;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.PublicTournaments;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;

namespace ZonarHub.Application.Features.PublicRegistrations;

/// <summary>Finds the teams a delegate may register in a showcase teams tournament (S2 of teams).</summary>
/// <param name="Q">Text to find in the team name, ignoring case and accents.</param>
public sealed record SearchPublicTeamsQuery(string Slug, string? Q) : IRequest<Result<PublicTeamSearchResponse>>;

/// <remarks>
/// Order and limits of the player search (<see cref="PublicPlayerSearch"/>): showcase tournament
/// (<see cref="PublicTournamentErrors.NotFound"/>), then the text (<see cref="PublicRegistrationErrors.SearchTooShort"/>),
/// at most <see cref="PublicPlayerSearch.MaxResults"/>. Only the active, approved teams of the tournament's organization and
/// sport are searched (<see cref="ITeamRepository.SearchApprovedAsync"/>). Each one carries only its id, name, member count
/// and whether it holds a pending, confirmed or waitlisted registration in the tournament.
/// </remarks>
public sealed class SearchPublicTeamsHandler : IRequestHandler<SearchPublicTeamsQuery, Result<PublicTeamSearchResponse>>
{
    private readonly PublicRegistrationScope _scope;
    private readonly ITeamRepository _teams;
    private readonly ITournamentRegistrationRepository _registrations;

    public SearchPublicTeamsHandler(
        IPublicTournamentReadRepository showcase,
        ITournamentAdminRepository tournaments,
        ITeamRepository teams,
        ITournamentRegistrationRepository registrations)
    {
        _scope = new PublicRegistrationScope(showcase, tournaments);
        _teams = teams;
        _registrations = registrations;
    }

    public async Task<Result<PublicTeamSearchResponse>> Handle(SearchPublicTeamsQuery request, CancellationToken cancellationToken)
    {
        var loaded = await _scope.LoadAsync(request.Slug, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<PublicTeamSearchResponse>(loaded.Error);

        var text = request.Q?.Trim() ?? string.Empty;
        if (text.Length < PublicPlayerSearch.MinLength)
            return Result.Failure<PublicTeamSearchResponse>(PublicRegistrationErrors.SearchTooShort);

        var tournament = loaded.Value;
        var found = await _teams.SearchApprovedAsync(
            new OrganizationId(tournament.OrganizationId), new SportId(tournament.SportId), text, PublicPlayerSearch.MaxResults, cancellationToken);
        if (found.Count == 0)
            return Result.Success(new PublicTeamSearchResponse([]));

        var registered = (await _registrations.ListByTournamentAsync(tournament.Id, null, cancellationToken))
            .Where(d => d.Registration.IsActive && d.Registration.TeamId is not null)
            .Select(d => d.Registration.TeamId!.Value)
            .ToHashSet();
        return Result.Success(new PublicTeamSearchResponse(found
            .Select(t => new PublicTeamResponse(t.Id.Value, t.Name, t.Members.Count, registered.Contains(t.Id)))
            .ToList()));
    }
}
