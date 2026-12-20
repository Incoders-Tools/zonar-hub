using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// EF Core read side of the public tournament showcase. The showcase filter, ordering and limit run in the
/// database; sport and organization are joined through their required foreign keys and the optional complex is
/// left-joined, so a tournament without complex has a null complex. Only public-safe columns
/// are projected, so admin-only data (observations, courts, points, sum value, owner ids) never leaves the store.
/// The tournament id is read only for internal lookups (its published draw).
/// </summary>
internal sealed class PublicTournamentReadRepository(ZonarHubDbContext context) : IPublicTournamentReadRepository
{
    private const string CancelledStatus = "cancelled";

    public async Task<IReadOnlyList<PublicTournamentRecord>> ListAsync(int limit, CancellationToken cancellationToken = default)
    {
        var rows = await Showcase(context.Tournaments.AsNoTracking())
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(ToRecord).ToList();
    }

    public async Task<PublicTournamentRecord?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        var row = await Showcase(context.Tournaments.AsNoTracking().Where(t => t.PublicSlug == slug))
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : ToRecord(row);
    }

    /// <summary>
    /// Public, active, shareable and not cancelled, ordered by start date then name. A missing status is not
    /// cancelled, so it is kept explicitly (SQL null semantics would drop it from a plain inequality).
    /// </summary>
    private IQueryable<PublicTournamentRow> Showcase(IQueryable<Rows.TournamentRow> tournaments) =>
        from t in tournaments
        where t.IsPublic && t.IsActive && t.PublicSlug != null && (t.Status == null || t.Status != CancelledStatus)
        join s in context.Sports on t.SportId equals s.Id
        join o in context.Organizations on t.OrganizationId equals o.Id
        join complex in context.Complexes on t.ComplexId equals (Guid?)complex.Id into complexes
        from c in complexes.DefaultIfEmpty()
        orderby t.StartDate, t.Name
        select new PublicTournamentRow(
            t.Id,
            t.PublicSlug!,
            t.Name,
            t.Description,
            t.Rules,
            t.StartDate,
            t.EndDate,
            t.RegistrationStartDate,
            t.RegistrationEndDate,
            t.Status,
            t.CategoryId,
            t.GenderId,
            t.ModalityId,
            t.MaxPairs,
            t.ImageUrl,
            t.CoverImageUrl,
            t.RegistrationFeePerPair,
            t.PrizeMoney,
            new PublicSportRecord(s.Key, s.Name, s.Icon, s.IconSource),
            c == null ? null : new PublicComplexRecord(c.Name, c.Address),
            new OrganizationEmbed(
                o.DisplayName,
                o.LogoUrl,
                o.Description,
                o.Type,
                o.IsActive,
                o.PublicProfileEnabled,
                o.WebsiteUrl,
                o.InstagramUrl,
                o.FacebookUrl,
                o.TiktokUrl,
                o.YoutubeUrl,
                o.WhatsappPhone,
                o.ContactEmail));

    private static PublicTournamentRecord ToRecord(PublicTournamentRow row) => new(
        row.Id,
        row.PublicSlug,
        row.Name,
        row.Description,
        row.Rules,
        row.StartDate,
        row.EndDate,
        row.RegistrationStartDate,
        row.RegistrationEndDate,
        row.Status,
        row.CategoryId,
        row.GenderId,
        row.ModalityId,
        row.MaxPairs,
        row.ImageUrl,
        row.CoverImageUrl,
        row.RegistrationFeePerPair,
        row.PrizeMoney,
        row.Sport,
        row.Complex,
        ToRecord(row.Organization));

    private static PublicOrganizationRecord ToRecord(OrganizationEmbed o) => new(
        o.DisplayName,
        o.LogoUrl,
        o.Description,
        o.Type,
        o.IsActive,
        OrganizationPublicProfile.Create(
            o.PublicProfileEnabled,
            o.WebsiteUrl,
            o.InstagramUrl,
            o.FacebookUrl,
            o.TiktokUrl,
            o.YoutubeUrl,
            o.WhatsappPhone,
            o.ContactEmail));

    private sealed record PublicTournamentRow(
        Guid Id,
        string PublicSlug,
        string Name,
        string? Description,
        string? Rules,
        DateOnly StartDate,
        DateOnly EndDate,
        DateOnly? RegistrationStartDate,
        DateOnly? RegistrationEndDate,
        string? Status,
        Guid? CategoryId,
        Guid? GenderId,
        Guid? ModalityId,
        int? MaxPairs,
        string? ImageUrl,
        string? CoverImageUrl,
        decimal? RegistrationFeePerPair,
        decimal? PrizeMoney,
        PublicSportRecord Sport,
        PublicComplexRecord? Complex,
        OrganizationEmbed Organization);

    private sealed record OrganizationEmbed(
        string DisplayName,
        string? LogoUrl,
        string? Description,
        string Type,
        bool IsActive,
        bool PublicProfileEnabled,
        string? WebsiteUrl,
        string? InstagramUrl,
        string? FacebookUrl,
        string? TiktokUrl,
        string? YoutubeUrl,
        string? WhatsappPhone,
        string? ContactEmail);
}
