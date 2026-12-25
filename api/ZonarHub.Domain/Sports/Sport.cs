using ZonarHub.Domain.Common;
using ZonarHub.Domain.Draws.Results;

namespace ZonarHub.Domain.Sports;

/// <summary>
/// Global sport catalog entry. Sports are not tenant-scoped; tenant-specific enablement
/// is handled through the <c>OrganizationSport</c> assignment.
/// </summary>
public sealed class Sport : Entity<SportId>
{
    private readonly List<Guid> _modalityIds = [];

    private Sport(SportId id) : base(id) { }

    public string Name { get; private set; } = string.Empty;
    public string Key { get; private set; } = string.Empty;
    public string Icon { get; private set; } = string.Empty;
    public SportIconSource IconSource { get; private set; }
    public IReadOnlyList<Guid> ModalityIds => _modalityIds.AsReadOnly();
    public int SortOrder { get; private set; }

    /// <summary>How its matches are scored by default: sets (padel, tennis) or goals (football, rugby).</summary>
    public ScoringKind ScoringKind { get; private set; } = ScoringKind.Sets;

    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<Sport> Create(
        SportId id,
        string name,
        string key,
        string icon,
        SportIconSource iconSource,
        IEnumerable<Guid>? modalityIds,
        int sortOrder,
        DateTime nowUtc,
        ScoringKind scoringKind = ScoringKind.Sets)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<Sport>(SportErrors.NameRequired);
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            return Result.Failure<Sport>(SportErrors.KeyRequired);
        }

        if (string.IsNullOrWhiteSpace(icon))
        {
            return Result.Failure<Sport>(SportErrors.IconRequired);
        }

        var modalityList = modalityIds?.Distinct().ToList() ?? [];
        if (modalityList.Count == 0)
        {
            return Result.Failure<Sport>(SportErrors.ModalityRequired);
        }

        if (!Enum.IsDefined(scoringKind))
        {
            return Result.Failure<Sport>(SportErrors.InvalidScoringKind);
        }

        var sport = new Sport(id)
        {
            Name = name.Trim(),
            Key = key.Trim().ToLowerInvariant(),
            Icon = icon.Trim(),
            IconSource = iconSource,
            SortOrder = sortOrder,
            ScoringKind = scoringKind,
            IsActive = true,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc,
        };

        sport._modalityIds.AddRange(modalityList);

        return Result.Success(sport);
    }

    public static Sport Reconstitute(
        SportId id,
        string name,
        string key,
        string icon,
        SportIconSource iconSource,
        IEnumerable<Guid>? modalityIds,
        int sortOrder,
        bool isActive,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        ScoringKind scoringKind = ScoringKind.Sets)
    {
        var sport = new Sport(id)
        {
            Name = name,
            Key = key,
            Icon = icon,
            IconSource = iconSource,
            SortOrder = sortOrder,
            ScoringKind = scoringKind,
            IsActive = isActive,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
        };

        if (modalityIds is not null)
        {
            sport._modalityIds.AddRange(modalityIds.Distinct());
        }

        return sport;
    }

    /// <param name="scoringKind">New scoring kind; <c>null</c> keeps the current one.</param>
    public Result Update(
        string name,
        string icon,
        SportIconSource iconSource,
        IEnumerable<Guid>? modalityIds,
        int sortOrder,
        bool isActive,
        DateTime nowUtc,
        ScoringKind? scoringKind = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure(SportErrors.NameRequired);
        }

        if (string.IsNullOrWhiteSpace(icon))
        {
            return Result.Failure(SportErrors.IconRequired);
        }

        var modalityList = modalityIds?.Distinct().ToList() ?? [];
        if (modalityList.Count == 0)
        {
            return Result.Failure(SportErrors.ModalityRequired);
        }

        if (scoringKind is { } kind && !Enum.IsDefined(kind))
        {
            return Result.Failure(SportErrors.InvalidScoringKind);
        }

        Name = name.Trim();
        ScoringKind = scoringKind ?? ScoringKind;
        Icon = icon.Trim();
        IconSource = iconSource;
        SortOrder = sortOrder;
        IsActive = isActive;
        UpdatedAtUtc = nowUtc;

        _modalityIds.Clear();
        _modalityIds.AddRange(modalityList);

        return Result.Success();
    }
}
