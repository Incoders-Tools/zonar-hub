using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.EmailTemplates;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// The email templates. Writes are tracked and stored by <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </summary>
internal sealed class EmailTemplateRepository(ZonarHubDbContext context) : IEmailTemplateRepository
{
    public async Task<EmailTemplate?> GetByIdAsync(EmailTemplateId id, CancellationToken cancellationToken = default)
    {
        var row = await context.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id.Value, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<EmailTemplate?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        var normalized = key.ToLowerInvariant().Trim();
        var row = await context.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Key == normalized, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<(IReadOnlyList<EmailTemplate> Items, int TotalCount)> ListAsync(
        EmailTemplateQuery query,
        CancellationToken cancellationToken = default)
    {
        var rows = context.EmailTemplates.AsNoTracking();

        if (CatalogRowWrites.ContainsTerm(query.KeyContains) is { } key)
        {
            rows = rows.Where(t => t.Key.ToLower().Contains(key));
        }

        if (query.IsActive is { } isActive)
        {
            rows = rows.Where(t => t.IsActive == isActive);
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderBy(t => t.Key)
            .Page(query.Page, query.PageSize)
            .ToListAsync(cancellationToken);

        return (page.Select(ToDomain).ToList(), totalCount);
    }

    public Task AddAsync(EmailTemplate template, CancellationToken cancellationToken = default)
    {
        context.EmailTemplates.Add(ToRow(template));
        return Task.CompletedTask;
    }

    public void Update(EmailTemplate template) =>
        context.TrackPatch(
            template.Id.Value,
            ToRow(template),
            nameof(EmailTemplateRow.Subject),
            nameof(EmailTemplateRow.HtmlBody),
            nameof(EmailTemplateRow.Description),
            nameof(EmailTemplateRow.IsActive),
            nameof(EmailTemplateRow.UpdatedAtUtc));

    public void Remove(EmailTemplate template) =>
        context.TrackDelete(template.Id.Value, () => new EmailTemplateRow { Id = template.Id.Value });

    private static EmailTemplate ToDomain(EmailTemplateRow row) =>
        EmailTemplate.Reconstitute(
            new EmailTemplateId(row.Id),
            row.Key,
            row.Subject,
            row.HtmlBody,
            row.Description,
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);

    private static EmailTemplateRow ToRow(EmailTemplate template) => new()
    {
        Id = template.Id.Value,
        Key = template.Key,
        Subject = template.Subject,
        HtmlBody = template.HtmlBody,
        Description = template.Description,
        IsActive = template.IsActive,
        CreatedAtUtc = template.CreatedAtUtc,
        UpdatedAtUtc = template.UpdatedAtUtc,
    };
}
