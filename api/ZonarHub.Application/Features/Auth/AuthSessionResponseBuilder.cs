using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Tenants;
using ZonarHub.Domain.Users;

namespace ZonarHub.Application.Features.Auth;

/// <summary>
/// Builds the <see cref="AuthResponse"/> of an existing user's session, shared by login and token refresh
/// so both return the same user, tenant and organization shape.
/// </summary>
internal static class AuthSessionResponseBuilder
{
    /// <summary>Lifetime of a refresh token issued at login or rotated on refresh.</summary>
    public const int RefreshTokenDays = 7;

    public static async Task<AuthResponse> BuildAsync(
        User user,
        string accessToken,
        string refreshToken,
        DateTime accessTokenExpiresAtUtc,
        ITenantRepository tenants,
        IUserOrganizationAssignmentRepository assignments,
        CancellationToken cancellationToken)
    {
        AuthTenantDto? tenantDto = null;
        if (user.TenantId is { } tenantGuid)
        {
            var tenant = await tenants.GetByIdAsync(new TenantId(tenantGuid), cancellationToken);
            if (tenant is not null)
                tenantDto = ToTenantDto(tenant);
        }

        var assignedOrganizationIds = await assignments.GetOrganizationIdsByUserIdAsync(
            user.Id.Value,
            cancellationToken);

        var manageableOrganizationIds = BuildManageableOrganizationIds(user.OrganizationId, assignedOrganizationIds);

        return new(
            accessToken,
            refreshToken,
            "Bearer",
            accessTokenExpiresAtUtc,
            new AuthUserDto(
                user.Id.Value.ToString(),
                user.Email,
                user.FullName,
                RoleToId(user.Role),
                RoleToString(user.Role),
                user.IsActive,
                user.CreatedAtUtc.ToString("o"),
                user.Phone,
                user.BirthDate?.ToString("yyyy-MM-dd"),
                user.AvatarUrl,
                user.TenantId?.ToString(),
                manageableOrganizationIds.Count > 0
                    ? manageableOrganizationIds.Select(id => id.ToString()).ToArray()
                    : null,
                user.OrganizationId?.ToString(),
                user.Locale,
                user.DateFormat),
            tenantDto);
    }

    private static IReadOnlyList<Guid> BuildManageableOrganizationIds(
        Guid? currentOrganizationId,
        IReadOnlyList<Guid> assignedOrganizationIds)
    {
        var result = new List<Guid>();

        if (currentOrganizationId.HasValue)
        {
            result.Add(currentOrganizationId.Value);
        }

        foreach (var organizationId in assignedOrganizationIds)
        {
            if (!result.Contains(organizationId))
            {
                result.Add(organizationId);
            }
        }

        return result;
    }

    private static AuthTenantDto ToTenantDto(Tenant t) =>
        new(t.Id.Value.ToString(), t.Name, t.Key, t.ContactEmail, "plan-1", t.PlanType.ToString().ToLowerInvariant());

    private static string RoleToId(UserRole role) => role switch
    {
        UserRole.SystemAdmin => "role001",
        UserRole.Admin => "role002",
        UserRole.Viewer => "role003",
        UserRole.Editor => "role004",
        UserRole.User => "role005",
        UserRole.Player => "role006",
        _ => "role003",
    };

    private static string RoleToString(UserRole role) => role switch
    {
        UserRole.SystemAdmin => "system_admin",
        UserRole.Admin => "admin",
        UserRole.Editor => "editor",
        UserRole.User => "user",
        UserRole.Player => "player",
        _ => "viewer",
    };
}
