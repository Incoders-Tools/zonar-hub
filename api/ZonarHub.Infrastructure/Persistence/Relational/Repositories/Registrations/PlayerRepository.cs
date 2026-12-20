using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Common.Pagination;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// EF Core store of players. Every query carries the organization filter. Writes are immediate; a violation of one of
/// the unique indexes becomes <see cref="PersistenceConflictException"/> with the matching <see cref="PlayerErrors"/>;
/// other store failures keep their provider exception. Email is stored trimmed and lowercase, so
/// <c>ux_players_organization_email</c> is case-insensitive. Timestamps are written and read as UTC.
/// </summary>
internal sealed class PlayerRepository(ZonarHubDbContext context, IDatabaseErrorClassifier errors) : IPlayerRepository
{
    private static readonly Dictionary<string, Error> UniqueIndexes = new(StringComparer.Ordinal)
    {
        ["ux_players_organization_email"] = PlayerErrors.EmailTaken,
        ["ux_players_organization_document"] = PlayerErrors.DocumentTaken,
        ["ux_players_organization_user"] = PlayerErrors.UserTaken,
    };

    public async Task<Player?> GetByIdAsync(OrganizationId organizationId, PlayerId id, CancellationToken cancellationToken = default)
    {
        var row = await Scoped(organizationId).FirstOrDefaultAsync(p => p.Id == id.Value, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<Player>> GetByIdsAsync(
        OrganizationId organizationId,
        IReadOnlyCollection<PlayerId> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
            return [];

        var values = ids.Select(id => id.Value).Distinct().ToList();
        var rows = await Scoped(organizationId).Where(p => values.Contains(p.Id)).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<PageResult<Player>> SearchAsync(PlayerSearch search, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(search);

        var paging = new PageRequest(search.Page, search.PageSize).Normalize();
        var query = Scoped(search.OrganizationId);
        if (!string.IsNullOrWhiteSpace(search.Text))
        {
            var needle = search.Text.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.FirstName.ToLower().Contains(needle)
                || p.LastName.ToLower().Contains(needle)
                || (p.Email != null && p.Email.ToLower().Contains(needle))
                || (p.DocumentId != null && p.DocumentId.ToLower().Contains(needle)));
        }

        if (search.IsActive is { } isActive)
            query = query.Where(p => p.IsActive == isActive);

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(p => p.LastName)
            .ThenBy(p => p.FirstName)
            .ThenBy(p => p.Id)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        return new PageResult<Player>(rows.Select(ToDomain).ToList(), paging.Page, paging.PageSize, total);
    }

    public async Task<Player?> FindByEmailAsync(OrganizationId organizationId, string email, CancellationToken cancellationToken = default)
    {
        if (Player.NormalizeEmail(email) is not { } normalized)
            return null;

        var row = await Scoped(organizationId).FirstOrDefaultAsync(p => p.Email == normalized, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<Player?> FindByDocumentAsync(OrganizationId organizationId, string documentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(documentId))
            return null;

        var trimmed = documentId.Trim();
        var row = await Scoped(organizationId).FirstOrDefaultAsync(p => p.DocumentId == trimmed, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task AddAsync(Player player, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(player);

        context.Players.Add(ToRow(player));
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (UniqueError(exception) is { } error)
        {
            throw new PersistenceConflictException(error);
        }
        finally
        {
            context.DetachAll<PlayerRow>();
        }
    }

    public async Task UpdateAsync(Player player, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(player);

        var row = ToRow(player);
        int updated;
        try
        {
            updated = await context.Players
                .Where(p => p.Id == row.Id && p.OrganizationId == row.OrganizationId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(p => p.UserId, row.UserId)
                        .SetProperty(p => p.FirstName, row.FirstName)
                        .SetProperty(p => p.LastName, row.LastName)
                        .SetProperty(p => p.Email, row.Email)
                        .SetProperty(p => p.Phone, row.Phone)
                        .SetProperty(p => p.DocumentId, row.DocumentId)
                        .SetProperty(p => p.BirthDate, row.BirthDate)
                        .SetProperty(p => p.GenderId, row.GenderId)
                        .SetProperty(p => p.CategoryId, row.CategoryId)
                        .SetProperty(p => p.Club, row.Club)
                        .SetProperty(p => p.IsActive, row.IsActive)
                        .SetProperty(p => p.UpdatedAtUtc, row.UpdatedAtUtc),
                    cancellationToken);
        }
        catch (Exception exception) when (UniqueError(exception) is { } error)
        {
            throw new PersistenceConflictException(error);
        }

        if (updated == 0)
            throw new PersistenceConflictException(PlayerErrors.NotFound);
    }

    private IQueryable<PlayerRow> Scoped(OrganizationId organizationId) =>
        context.Players.AsNoTracking().Where(p => p.OrganizationId == organizationId.Value);

    private Error? UniqueError(Exception exception) =>
        errors.Classify(exception) is { Kind: DatabaseErrorKind.UniqueViolation, ConstraintName: { } name }
        && UniqueIndexes.TryGetValue(name, out var error)
            ? error
            : null;

    private static Player ToDomain(PlayerRow row) => Player.Reconstitute(
        new PlayerId(row.Id),
        new OrganizationId(row.OrganizationId),
        row.UserId is { } user ? new UserId(user) : null,
        new PlayerDetails(row.FirstName, row.LastName, row.Email, row.Phone, row.DocumentId, row.BirthDate, row.GenderId, row.CategoryId, row.Club),
        row.IsActive,
        DateTime.SpecifyKind(row.CreatedAtUtc, DateTimeKind.Utc),
        DateTime.SpecifyKind(row.UpdatedAtUtc, DateTimeKind.Utc));

    private static PlayerRow ToRow(Player player) => new()
    {
        Id = player.Id.Value,
        OrganizationId = player.OrganizationId.Value,
        UserId = player.UserId?.Value,
        FirstName = player.FirstName,
        LastName = player.LastName,
        Email = Player.NormalizeEmail(player.Email),
        Phone = player.Phone,
        DocumentId = player.DocumentId,
        BirthDate = player.BirthDate,
        GenderId = player.GenderId,
        CategoryId = player.CategoryId,
        Club = player.Club,
        IsActive = player.IsActive,
        CreatedAtUtc = DateTime.SpecifyKind(player.CreatedAtUtc, DateTimeKind.Utc),
        UpdatedAtUtc = DateTime.SpecifyKind(player.UpdatedAtUtc, DateTimeKind.Utc),
    };
}
