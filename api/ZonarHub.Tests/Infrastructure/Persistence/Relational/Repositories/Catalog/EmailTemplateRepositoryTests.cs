using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.EmailTemplates;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog.CatalogDatabase;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Catalog;

[Collection(PostgreSqlCollection.Name)]
public sealed class EmailTemplateRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly EmailTemplateId WelcomeId = new(Guid.Parse("81fd80fe-0dfa-4d3a-b746-d88f02590f1f"));

    [Fact]
    public async Task GetById_ReturnsTheSeededTemplateWithEveryField()
    {
        await using var context = await OpenAsync(fixture, GetType());

        var template = await new EmailTemplateRepository(context).GetByIdAsync(WelcomeId);

        Assert.NotNull(template);
        Assert.Equal("auth.welcome", template.Key);
        Assert.Equal("Bienvenido a ZonarHub", template.Subject);
        Assert.Contains("{{full_name}}", template.HtmlBody, StringComparison.Ordinal);
        Assert.Equal("Bienvenida luego del registro exitoso.", template.Description);
        Assert.True(template.IsActive);
    }

    [Fact]
    public async Task GetById_WhenMissing_ReturnsNull()
    {
        await using var context = await OpenAsync(fixture, GetType());

        Assert.Null(await new EmailTemplateRepository(context).GetByIdAsync(EmailTemplateId.New()));
    }

    [Fact]
    public async Task GetByKey_LowercasesAndTrimsTheKey()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new EmailTemplateRepository(context);

        Assert.Equal(WelcomeId, (await repository.GetByKeyAsync(" AUTH.Welcome  "))?.Id);
        Assert.Null(await repository.GetByKeyAsync("missing." + Token()));
    }

    [Fact]
    public async Task List_FiltersByKeyIgnoringCaseAndByActive_OrdersByKey_AndPages()
    {
        var tag = Token();
        await SeedAsync(
            NewTemplate($"t.{tag}.c"),
            NewTemplate($"t.{tag}.a", isActive: false),
            NewTemplate($"t.{tag}.b"));
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new EmailTemplateRepository(context);

        var all = await repository.ListAsync(new EmailTemplateQuery(tag.ToUpperInvariant(), null, 1, int.MaxValue));
        var secondPage = await repository.ListAsync(new EmailTemplateQuery(tag, null, 2, 2));
        var inactive = await repository.ListAsync(new EmailTemplateQuery($"*{tag}%", false, 1, 10));

        Assert.Equal(3, all.TotalCount);
        Assert.Equal([$"t.{tag}.a", $"t.{tag}.b", $"t.{tag}.c"], all.Items.Select(t => t.Key));
        Assert.Equal(3, secondPage.TotalCount);
        Assert.Equal([$"t.{tag}.c"], secondPage.Items.Select(t => t.Key));
        Assert.Equal([$"t.{tag}.a"], inactive.Items.Select(t => t.Key));
        Assert.Equal(1, inactive.TotalCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("%*")]
    public async Task List_WithoutASearchTerm_ReturnsEveryTemplate(string? keyContains)
    {
        await using var context = await OpenAsync(fixture, GetType());

        var (items, totalCount) = await new EmailTemplateRepository(context)
            .ListAsync(new EmailTemplateQuery(keyContains, null, 1, int.MaxValue));

        Assert.Equal(await context.EmailTemplates.CountAsync(), totalCount);
        Assert.Equal(totalCount, items.Count);
    }

    [Fact]
    public async Task Add_IsStoredBySaveChanges()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var template = NewTemplate("t.add." + Token());

        await new EmailTemplateRepository(context).AddAsync(template);

        Assert.Null(await ReadAsync(template.Id));
        await new EfUnitOfWork(context).SaveChangesAsync();
        var stored = await ReadAsync(template.Id);
        Assert.NotNull(stored);
        Assert.Equal(template.Key, stored.Key);
        Assert.Equal("Subject", stored.Subject);
        Assert.Equal("<p>Body</p>", stored.HtmlBody);
        Assert.Equal("Description", stored.Description);
        Assert.Equal(Created, stored.CreatedAtUtc);
        Assert.Equal(Updated, stored.UpdatedAtUtc);
    }

    [Fact]
    public async Task Add_WithATakenKey_IsRefusedByUxEmailTemplatesKey()
    {
        await using var context = await OpenAsync(fixture, GetType());
        var template = NewTemplate("auth.welcome");

        await new EmailTemplateRepository(context).AddAsync(template);
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => new EfUnitOfWork(context).SaveChangesAsync());

        AssertUniqueViolation(refused, "ux_email_templates_key");
        Assert.Null(await ReadAsync(template.Id));
    }

    [Fact]
    public async Task Update_StoresTheEditableFields_ButNotTheKeyOrCreationTime()
    {
        var template = NewTemplate("t.update." + Token());
        await SeedAsync(template);
        await using var context = await OpenAsync(fixture, GetType());
        var changed = EmailTemplate.Reconstitute(template.Id, "changed.key", "New subject", "<p>New</p>", null, false, Now, Now);

        new EmailTemplateRepository(context).Update(changed);
        await new EfUnitOfWork(context).SaveChangesAsync();

        var stored = await ReadAsync(template.Id);
        Assert.NotNull(stored);
        Assert.Equal(template.Key, stored.Key);
        Assert.Equal("New subject", stored.Subject);
        Assert.Equal("<p>New</p>", stored.HtmlBody);
        Assert.Null(stored.Description);
        Assert.False(stored.IsActive);
        Assert.Equal(Created, stored.CreatedAtUtc);
        Assert.Equal(Now, stored.UpdatedAtUtc);
    }

    [Fact]
    public async Task Remove_DeletesTheTemplateOnSaveChanges()
    {
        var template = NewTemplate("t.remove." + Token());
        await SeedAsync(template);
        await using var context = await OpenAsync(fixture, GetType());

        new EmailTemplateRepository(context).Remove(template);
        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Null(await ReadAsync(template.Id));
    }

    private static EmailTemplate NewTemplate(string key, bool isActive = true) =>
        EmailTemplate.Reconstitute(EmailTemplateId.New(), key, "Subject", "<p>Body</p>", "Description", isActive, Created, Updated);

    private async Task SeedAsync(params EmailTemplate[] templates)
    {
        await using var context = await OpenAsync(fixture, GetType());
        var repository = new EmailTemplateRepository(context);
        foreach (var template in templates)
        {
            await repository.AddAsync(template);
        }

        await new EfUnitOfWork(context).SaveChangesAsync();
    }

    private async Task<EmailTemplate?> ReadAsync(EmailTemplateId id)
    {
        await using var context = await OpenAsync(fixture, GetType());
        return await new EmailTemplateRepository(context).GetByIdAsync(id);
    }
}
