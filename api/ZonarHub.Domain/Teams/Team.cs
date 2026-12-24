using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Sports;

namespace ZonarHub.Domain.Teams;

/// <summary>
/// A team of one organization and one sport (S1 of teams): its players (<see cref="Members"/>, in order) and an optional
/// captain among them. The name is unique per organization and sport ignoring case (<see cref="NormalizeName"/>); the store
/// enforces it. A player may belong to several teams, but never to two teams registered in the same tournament (S3); the
/// registrations enforce that. A team created on the public registration form waits for the organizer's approval
/// (<see cref="TeamStatus"/>).
/// </summary>
public sealed class Team : Entity<TeamId>
{
    public const int MaxNameLength = 120;
    public const int MaxLogoUrlLength = 500;
    public const int MaxNotesLength = 2000;

    /// <summary>Most members of a team; also the highest <c>teamMaxMembers</c> of a tournament (<see cref="TeamSize"/>).</summary>
    public const int MaxMembers = 50;

    /// <summary>Key of the tournament modality whose registrations are teams.</summary>
    public const string ModalityKey = "teams";

    private Team(TeamId id) : base(id) { }

    public OrganizationId OrganizationId { get; private set; }
    public SportId SportId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Guid? CategoryId { get; private set; }
    public string? LogoUrl { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>The organizer's approval; changed only by <see cref="Approve"/> and <see cref="Reject"/>.</summary>
    public TeamStatus Status { get; private set; } = TeamStatus.Active;

    /// <summary>When the team started waiting for approval; null unless <see cref="TeamStatus.PendingApproval"/>.</summary>
    public DateTime? PendingSinceUtc { get; private set; }

    /// <summary>The members in their order, each once.</summary>
    public IReadOnlyList<PlayerId> Members { get; private set; } = [];

    /// <summary>One of the <see cref="Members"/>, or null.</summary>
    public PlayerId? CaptainPlayerId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Team Reconstitute(
        TeamId id,
        OrganizationId organizationId,
        TeamDetails details,
        bool isActive,
        TeamStatus status,
        DateTime? pendingSinceUtc,
        DateTime createdAtUtc,
        DateTime updatedAtUtc)
    {
        var team = new Team(id)
        {
            OrganizationId = organizationId,
            IsActive = isActive,
            Status = status,
            PendingSinceUtc = pendingSinceUtc,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
        };
        team.Apply(details);
        return team;
    }

    /// <summary>A new active, approved team.</summary>
    public static Result<Team> Create(TeamId id, OrganizationId organizationId, TeamDetails details, DateTime nowUtc)
    {
        if (organizationId.Value == Guid.Empty)
            return Result.Failure<Team>(TeamErrors.OrganizationIdRequired);

        var normalized = Normalize(details);
        if (normalized.IsFailure)
            return Result.Failure<Team>(normalized.Error);

        var team = new Team(id)
        {
            OrganizationId = organizationId,
            IsActive = true,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc,
        };
        team.Apply(normalized.Value);
        return Result.Success(team);
    }

    /// <summary>A new active team waiting for the organizer's approval since <paramref name="nowUtc"/>, with the rules of <see cref="Create"/>.</summary>
    public static Result<Team> CreatePendingApproval(TeamId id, OrganizationId organizationId, TeamDetails details, DateTime nowUtc)
    {
        var created = Create(id, organizationId, details, nowUtc);
        if (created.IsFailure)
            return created;

        created.Value.Status = TeamStatus.PendingApproval;
        created.Value.PendingSinceUtc = nowUtc;
        return created;
    }

    /// <summary>Replaces the details and activity; nothing changes when the details are invalid. The status is kept.</summary>
    public Result Update(TeamDetails details, bool isActive, DateTime nowUtc)
    {
        var normalized = Normalize(details);
        if (normalized.IsFailure)
            return Result.Failure(normalized.Error);

        Apply(normalized.Value);
        IsActive = isActive;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    /// <summary>Approves a pending or rejected team (clearing <see cref="PendingSinceUtc"/>); an approved team is left unchanged.</summary>
    public Result Approve(DateTime nowUtc)
    {
        if (Status != TeamStatus.Active)
            SetStatus(TeamStatus.Active, nowUtc);

        return Result.Success();
    }

    /// <summary>
    /// Rejects a pending team (clearing <see cref="PendingSinceUtc"/>); a rejected team is left unchanged and an approved one
    /// is <see cref="TeamErrors.InvalidStatusTransition"/>.
    /// </summary>
    public Result Reject(DateTime nowUtc)
    {
        if (Status == TeamStatus.Active)
            return Result.Failure(TeamErrors.InvalidStatusTransition);

        if (Status == TeamStatus.PendingApproval)
            SetStatus(TeamStatus.Rejected, nowUtc);

        return Result.Success();
    }

    /// <summary>The stored form of a name for the case-insensitive unique index: trimmed and lowercase.</summary>
    public static string NormalizeName(string name) => name.Trim().ToLowerInvariant();

    private static Result<TeamDetails> Normalize(TeamDetails details)
    {
        if (details.SportId.Value == Guid.Empty)
            return Result.Failure<TeamDetails>(TeamErrors.SportRequired);

        var name = details.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            return Result.Failure<TeamDetails>(TeamErrors.NameRequired);

        if (name.Length > MaxNameLength)
            return Result.Failure<TeamDetails>(TeamErrors.NameTooLong);

        var logoUrl = Optional(details.LogoUrl);
        var notes = Optional(details.Notes);
        if (logoUrl is { Length: > MaxLogoUrlLength } || notes is { Length: > MaxNotesLength })
            return Result.Failure<TeamDetails>(TeamErrors.FieldTooLong);

        var members = details.Members ?? [];
        if (members.Count > MaxMembers)
            return Result.Failure<TeamDetails>(TeamErrors.TooManyMembers);

        if (members.Any(m => m.Value == Guid.Empty) || members.Distinct().Count() != members.Count)
            return Result.Failure<TeamDetails>(TeamErrors.InvalidMember);

        if (details.CaptainPlayerId is { } captain && !members.Contains(captain))
            return Result.Failure<TeamDetails>(TeamErrors.InvalidCaptain);

        return Result.Success(details with { Name = name, LogoUrl = logoUrl, Notes = notes, Members = members.ToList() });
    }

    private void SetStatus(TeamStatus status, DateTime nowUtc)
    {
        Status = status;
        PendingSinceUtc = null;
        UpdatedAtUtc = nowUtc;
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Apply(TeamDetails details)
    {
        SportId = details.SportId;
        Name = details.Name;
        CategoryId = details.CategoryId;
        LogoUrl = details.LogoUrl;
        Notes = details.Notes;
        Members = details.Members.ToList();
        CaptainPlayerId = details.CaptainPlayerId;
    }
}

/// <summary>
/// Editable data of a <see cref="Team"/>. <see cref="CategoryId"/> references the <c>categories</c> catalog; the
/// <see cref="Members"/> are players of the team's organization.
/// </summary>
public sealed record TeamDetails(
    string Name,
    SportId SportId,
    Guid? CategoryId,
    string? LogoUrl,
    string? Notes,
    IReadOnlyList<PlayerId> Members,
    PlayerId? CaptainPlayerId);
