using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// <see cref="IUserRepository"/> over <c>users</c>. Adds, updates and removals are tracked and committed by the unit
/// of work.
/// </summary>
internal sealed class UserRepository(ZonarHubDbContext context) : IUserRepository
{
    private const string SystemAdminRole = "system_admin";

    public async Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken = default)
    {
        var row = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id.Value, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.ToLowerInvariant().Trim();
        var row = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == normalized, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.ToLowerInvariant().Trim();
        return context.Users.AnyAsync(u => u.Email == normalized, cancellationToken);
    }

    public Task<bool> ExistsByPhoneAsync(string phone, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizePhone(phone);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return Task.FromResult(false);
        }

        return context.Users.AnyAsync(u => u.Phone == normalized, cancellationToken);
    }

    public async Task<User?> GetByRefreshTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var trimmed = token.Trim();
        var row = await context.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.RefreshToken == trimmed, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> ListAsync(
        UserQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.Membership is { } membership)
        {
            // Role exclusion is not defined together with membership; fail closed rather than leak the role.
            if (query.ExcludeRole is not null)
            {
                throw new NotSupportedException("Excluding a role is not supported together with an organization membership filter.");
            }

            return await ListByOrganizationAsync(query, membership, cancellationToken);
        }

        var rows = context.Users.AsNoTracking();

        if (query.TenantId is { } tenantId)
        {
            rows = rows.Where(u => u.TenantId == tenantId);
        }

        if (SearchText.ContainsNeedle(query.Search) is { } needle)
        {
            rows = rows.Where(u => u.Email.ToLower().Contains(needle) || u.FullName.ToLower().Contains(needle));
        }

        if (query.Role is { } role)
        {
            var storageRole = ToStorageRole(role);
            rows = rows.Where(u => u.Role == storageRole);
        }

        if (query.ExcludeRole is { } excludeRole)
        {
            var excludedRole = ToStorageRole(excludeRole);
            rows = rows.Where(u => u.Role != excludedRole);
        }

        if (query.IsActive is { } isActive)
        {
            rows = rows.Where(u => u.IsActive == isActive);
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderBy(u => u.Email)
            .Skip(Math.Max(0, query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (page.Select(ToDomain).ToList(), totalCount);
    }

    /// <summary>
    /// Lists users whose primary organization or one of whose assignments is the organization, filtered before paging
    /// and counting, ordered by email then id. A tenant-scoped list never includes system administrators; the search
    /// matches email or full name literally and case-insensitively.
    /// </summary>
    private async Task<(IReadOnlyList<User> Items, int TotalCount)> ListByOrganizationAsync(
        UserQuery query,
        UserOrganizationMembership membership,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(query.PageSize, 1, nameof(query.PageSize));

        var organizationId = membership.OrganizationId;
        var assignments = context.UserOrganizationAssignments;
        var rows = context.Users.AsNoTracking();

        if (query.TenantId is { } tenantId)
        {
            rows = rows.Where(u => u.TenantId == tenantId && u.Role != SystemAdminRole);
        }

        if (membership.IncludeUnassignedOfTenantId is { } unassignedTenantId)
        {
            rows = rows.Where(u =>
                u.OrganizationId == organizationId
                || assignments.Any(a => a.UserId == u.Id && a.OrganizationId == organizationId)
                || (u.TenantId == unassignedTenantId
                    && u.OrganizationId == null
                    && !assignments.Any(a => a.UserId == u.Id)));
        }
        else
        {
            rows = rows.Where(u =>
                u.OrganizationId == organizationId
                || assignments.Any(a => a.UserId == u.Id && a.OrganizationId == organizationId));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var needle = query.Search.Trim().ToLowerInvariant();
            rows = rows.Where(u => u.Email.ToLower().Contains(needle) || u.FullName.ToLower().Contains(needle));
        }

        if (query.Role is { } role)
        {
            var storageRole = ToStorageRole(role);
            rows = rows.Where(u => u.Role == storageRole);
        }

        if (query.IsActive is { } isActive)
        {
            rows = rows.Where(u => u.IsActive == isActive);
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderBy(u => u.Email)
            .ThenBy(u => u.Id)
            .Skip(Math.Max(0, query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (page.Select(ToDomain).ToList(), totalCount);
    }

    public Task AddAsync(User user, CancellationToken cancellationToken = default)
    {
        context.Users.Add(ToRow(user));
        return Task.CompletedTask;
    }

    public void Update(User user)
    {
        var id = user.Id.Value;
        TrackedRows.Update(context, ToRow(user), row => row.Id == id, nameof(UserRow.CreatedAtUtc));
    }

    /// <summary>
    /// Deletes the user when it exists; removing an unknown user changes nothing.
    /// </summary>
    public async Task RemoveAsync(UserId id, CancellationToken cancellationToken = default)
    {
        var userId = id.Value;
        if (TrackedRows.TryDiscard<UserRow>(context, row => row.Id == userId))
        {
            return;
        }

        if (await context.Users.AnyAsync(u => u.Id == userId, cancellationToken))
        {
            context.Users.Remove(new UserRow { Id = userId });
        }
    }

    private static User ToDomain(UserRow row) => User.Reconstitute(
        new UserId(row.Id),
        row.Email,
        row.FullName,
        row.Phone,
        row.BirthDate,
        row.PasswordHash,
        ParseRole(row.Role, row.RoleId),
        row.TenantId,
        row.OrganizationId,
        row.AvatarUrl,
        row.Locale,
        row.DateFormat,
        row.IsEmailVerified,
        row.IsActive,
        row.CreatedAtUtc,
        row.UpdatedAtUtc,
        row.VerificationCode,
        row.VerificationCodeExpiresAtUtc,
        row.PasswordResetToken,
        row.PasswordResetTokenExpiresAtUtc,
        row.RefreshToken,
        row.RefreshTokenExpiresAtUtc);

    private static UserRow ToRow(User user) => new()
    {
        Id = user.Id.Value,
        Email = user.Email,
        FullName = user.FullName,
        Phone = NormalizePhone(user.Phone),
        BirthDate = user.BirthDate,
        PasswordHash = user.PasswordHash,
        Role = ToStorageRole(user.Role),
        RoleId = ToStorageRoleId(user.Role),
        TenantId = user.TenantId,
        OrganizationId = user.OrganizationId,
        AvatarUrl = user.AvatarUrl,
        Locale = user.Locale,
        DateFormat = user.DateFormat,
        IsEmailVerified = user.IsEmailVerified,
        IsActive = user.IsActive,
        CreatedAtUtc = user.CreatedAtUtc,
        UpdatedAtUtc = user.UpdatedAtUtc,
        VerificationCode = user.VerificationCode,
        VerificationCodeExpiresAtUtc = user.VerificationCodeExpiresAtUtc,
        PasswordResetToken = user.PasswordResetToken,
        PasswordResetTokenExpiresAtUtc = user.PasswordResetTokenExpiresAtUtc,
        RefreshToken = user.RefreshToken,
        RefreshTokenExpiresAtUtc = user.RefreshTokenExpiresAtUtc,
    };

    private static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        return phone
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("(", string.Empty, StringComparison.Ordinal)
            .Replace(")", string.Empty, StringComparison.Ordinal)
            .Trim();
    }

    private static UserRole ParseRole(string value, string roleId)
    {
        var parsedByName = value.ToLowerInvariant() switch
        {
            "system_admin" => UserRole.SystemAdmin,
            "admin" => UserRole.Admin,
            "editor" => UserRole.Editor,
            "user" => UserRole.User,
            "player" => UserRole.Player,
            "viewer" => UserRole.Viewer,
            _ => (UserRole?)null,
        };

        if (parsedByName.HasValue)
        {
            return parsedByName.Value;
        }

        return roleId.Trim().ToLowerInvariant() switch
        {
            "role001" => UserRole.SystemAdmin,
            "role002" => UserRole.Admin,
            "role003" => UserRole.Viewer,
            "role004" => UserRole.Editor,
            "role005" => UserRole.User,
            "role006" => UserRole.Player,
            _ => UserRole.Viewer,
        };
    }

    private static string ToStorageRole(UserRole role) => role switch
    {
        UserRole.SystemAdmin => SystemAdminRole,
        UserRole.Admin => "admin",
        UserRole.Editor => "editor",
        UserRole.User => "user",
        UserRole.Player => "player",
        _ => "viewer",
    };

    private static string ToStorageRoleId(UserRole role) => role switch
    {
        UserRole.SystemAdmin => "role001",
        UserRole.Admin => "role002",
        UserRole.Viewer => "role003",
        UserRole.Editor => "role004",
        UserRole.User => "role005",
        UserRole.Player => "role006",
        _ => "role003",
    };
}
