namespace OrganicOption.Shared.Security;

/// <summary>Keycloak realm role names.</summary>
public static class AppRoles
{
    public const string Customer = "customer";
    public const string Farmer = "farmer";
    public const string Rider = "rider";
    public const string Admin = "admin";
    public const string SuperAdmin = "super-admin";

    public static readonly string[] All = { Customer, Farmer, Rider, Admin, SuperAdmin };
}

/// <summary>Authorization policy names used by the Authorize* attributes.</summary>
public static class AppPolicies
{
    public const string Customer = "CustomerPolicy";
    public const string Farmer = "FarmerPolicy";
    public const string Rider = "RiderPolicy";
    public const string Admin = "AdminPolicy";
    public const string SuperAdmin = "SuperAdminPolicy";
}
