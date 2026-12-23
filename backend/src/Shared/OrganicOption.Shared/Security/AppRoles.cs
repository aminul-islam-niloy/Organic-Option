namespace OrganicOption.Shared.Security;

/// <summary>Keycloak realm role names.</summary>
public static class AppRoles
{
    public const string Customer = "customer";
    public const string Farmer = "farmer";
    public const string Rider = "rider";
    public const string Admin = "admin";
    public const string SuperAdmin = "super-admin";

    /// <summary>Customer service: only the help-centre requests in the admin app (BR-83).</summary>
    public const string Support = "support";

    public static readonly string[] All = { Customer, Farmer, Rider, Admin, SuperAdmin, Support };

    /// <summary>Roles that may sign in to the admin app.</summary>
    public static readonly string[] Staff = { Admin, SuperAdmin, Support };
}

/// <summary>Authorization policy names used by the Authorize* attributes.</summary>
public static class AppPolicies
{
    public const string Customer = "CustomerPolicy";
    public const string Farmer = "FarmerPolicy";
    public const string Rider = "RiderPolicy";
    public const string Admin = "AdminPolicy";
    public const string SuperAdmin = "SuperAdminPolicy";
    public const string Support = "SupportPolicy";
}
