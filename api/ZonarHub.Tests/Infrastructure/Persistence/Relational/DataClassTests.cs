using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ZonarHub.ApiService.Configuration;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

public sealed class DataClassTests
{
    private static readonly IReadOnlyDictionary<string, DataClass> ExpectedClasses = new Dictionary<string, DataClass>
    {
        ["sports"] = DataClass.System,
        ["genders"] = DataClass.System,
        ["categories"] = DataClass.System,
        ["tournament_modalities"] = DataClass.System,
        ["tournament_statuses"] = DataClass.System,
        ["tournament_rules"] = DataClass.System,
        ["roles"] = DataClass.System,
        ["system_modules"] = DataClass.System,
        ["system_tools"] = DataClass.System,
        ["email_templates"] = DataClass.System,
        ["system_settings"] = DataClass.Configuration,
        ["tenants"] = DataClass.Tenant,
        ["users"] = DataClass.Tenant,
        ["organizations"] = DataClass.Tenant,
        ["plans"] = DataClass.System,
        ["user_organization_assignments"] = DataClass.Tenant,
        ["user_organization_permissions"] = DataClass.Tenant,
        ["organization_sports"] = DataClass.Tenant,
        ["tenant_sports"] = DataClass.Tenant,
        ["complexes"] = DataClass.Tenant,
        ["courts"] = DataClass.Tenant,
        ["court_sports"] = DataClass.Tenant,
        ["tournaments"] = DataClass.Tenant,
        ["players"] = DataClass.Tenant,
        ["teams"] = DataClass.Tenant,
        ["team_members"] = DataClass.Tenant,
        ["tournament_eligibility_profiles"] = DataClass.Tenant,
        ["tournament_eligibility_profile_slots"] = DataClass.Tenant,
        ["tournament_registrations"] = DataClass.Tenant,
        ["tournament_registration_participants"] = DataClass.Tenant,
        ["tournament_draws"] = DataClass.Tenant,
        ["tournament_draw_match_results"] = DataClass.Tenant,
        ["tournament_court_slots"] = DataClass.Tenant,
        ["tournament_match_schedules"] = DataClass.Tenant,
        ["organization_api_keys"] = DataClass.Tenant,
        ["integration_idempotency_records"] = DataClass.Tenant,
        ["impersonation_sessions"] = DataClass.Audit,
        ["impersonation_audit"] = DataClass.Audit,
    };

    [Fact]
    public void EveryTable_HasTheDataClassOfItsRole()
    {
        var actual = DesignModel().GetEntityTypes().ToDictionary(e => e.GetTableName()!, e => e.FindDataClass());

        Assert.Equal(
            ExpectedClasses.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (p.Key, (DataClass?)p.Value)),
            actual.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (p.Key, p.Value)));
    }

    [Fact]
    public void OnlySystemTables_AreSeeded()
    {
        Assert.All(DesignModel().GetEntityTypes(), entity =>
            Assert.Equal(entity.FindDataClass() == DataClass.System, entity.GetSeedData().Any()));
    }

    [Fact]
    public void DataDictionary_ListsEveryTableWithItsClassSeedAndPreservation()
    {
        var rows = ReadDictionaryRows();

        Assert.Equal(
            DesignModel().GetEntityTypes()
                .Select(e => (Table: e.GetTableName()!, Class: e.FindDataClass().ToString()!))
                .OrderBy(r => r.Table, StringComparer.Ordinal),
            rows.Select(r => (r.Table, r.Class)).OrderBy(r => r.Table, StringComparer.Ordinal));

        Assert.All(rows, row =>
        {
            var isCatalog = row.Class == nameof(DataClass.System);
            var preserved = isCatalog || row.Class == nameof(DataClass.Configuration);
            Assert.Equal(isCatalog ? "HasData" : "API", row.SeededBy);
            Assert.Equal(preserved ? "yes" : "no", row.Preserve);
        });
    }

    [Fact]
    public void FindDataClass_ReturnsNull_WhenTheAnnotationIsMissingOrUnknown()
    {
        var builder = new ModelBuilder();
        builder.Entity<UnclassifiedProbe>();
        builder.Entity<MisclassifiedProbe>().HasAnnotation(DataClassAnnotations.AnnotationName, "Archive");
        builder.Entity<ClassifiedProbe>().HasDataClass(DataClass.Audit);

        Assert.Null(builder.Model.FindEntityType(typeof(UnclassifiedProbe))!.FindDataClass());
        Assert.Null(builder.Model.FindEntityType(typeof(MisclassifiedProbe))!.FindDataClass());
        Assert.Equal(DataClass.Audit, builder.Model.FindEntityType(typeof(ClassifiedProbe))!.FindDataClass());
    }

    // The design-time model keeps seed data and every annotation, as migrations see them.
    private static IModel DesignModel()
    {
        using var context = ZonarHubDesignTimeDbContextFactory.Create(_ => null);
        return context.GetService<IDesignTimeModel>().Model;
    }

    private static List<DictionaryRow> ReadDictionaryRows()
    {
        var apiRoot = Path.GetDirectoryName(DotEnvFile.FindRepositoryFile(AppContext.BaseDirectory))!;
        var lines = File.ReadAllLines(Path.Combine(apiRoot, "docs", "persistence", "data-dictionary.md"));

        // Rows of the "Tables" section: | `table` | Class | Seeded by | yes/no | notes |
        return lines
            .SkipWhile(line => line != "## Tables")
            .Where(line => line.StartsWith("| `", StringComparison.Ordinal))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries))
            .Select(cells => new DictionaryRow(cells[1].Trim('`'), cells[2], cells[3], cells[4]))
            .ToList();
    }

    private sealed record DictionaryRow(string Table, string Class, string SeededBy, string Preserve);

    private sealed class UnclassifiedProbe
    {
        public int Id { get; set; }
    }

    private sealed class MisclassifiedProbe
    {
        public int Id { get; set; }
    }

    private sealed class ClassifiedProbe
    {
        public int Id { get; set; }
    }
}
