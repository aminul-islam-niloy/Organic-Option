using Microsoft.AspNetCore.Authorization;

namespace OrganicOption.Shared.Security;

/// <summary>Requires the Keycloak realm role <c>customer</c>.</summary>
public sealed class AuthorizeCustomerAttribute : AuthorizeAttribute
{
    public AuthorizeCustomerAttribute() => Policy = AppPolicies.Customer;
}

/// <summary>Requires the Keycloak realm role <c>farmer</c>.</summary>
public sealed class AuthorizeFarmerAttribute : AuthorizeAttribute
{
    public AuthorizeFarmerAttribute() => Policy = AppPolicies.Farmer;
}

/// <summary>Requires the Keycloak realm role <c>rider</c>.</summary>
public sealed class AuthorizeRiderAttribute : AuthorizeAttribute
{
    public AuthorizeRiderAttribute() => Policy = AppPolicies.Rider;
}

/// <summary>Requires <c>admin</c> or <c>super-admin</c>.</summary>
public sealed class AuthorizeAdminAttribute : AuthorizeAttribute
{
    public AuthorizeAdminAttribute() => Policy = AppPolicies.Admin;
}

/// <summary>Requires <c>support</c>, <c>admin</c> or <c>super-admin</c> (BR-83).</summary>
public sealed class AuthorizeSupportAttribute : AuthorizeAttribute
{
    public AuthorizeSupportAttribute() => Policy = AppPolicies.Support;
}

/// <summary>Requires <c>super-admin</c>.</summary>
public sealed class AuthorizeSuperAdminAttribute : AuthorizeAttribute
{
    public AuthorizeSuperAdminAttribute() => Policy = AppPolicies.SuperAdmin;
}
