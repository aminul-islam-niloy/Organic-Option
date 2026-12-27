using System.Net;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.HttpOverrides;
using OrganicOption.Common.Contracts;

namespace OrganicOption.WebApi.Infrastructure;

/// <summary>What is different on a server for real people (SEC-006). Local work keeps the easy values of appsettings.json.</summary>
public static class Hardening
{
    /// <summary>
    /// The proxy in front of the API, whose word about the caller's address is taken (<c>Proxy:Known</c>: addresses or networks like
    /// 10.0.0.0/8). Without it the limits per address would count everybody as the proxy, or believe an address somebody made up.
    /// </summary>
    public static ForwardedHeadersOptions Proxy(IConfiguration configuration)
    {
        var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
        foreach (var known in configuration.GetSection("Proxy:Known").Get<string[]>() ?? [])
            if (known.Contains('/')) options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(known));
            else options.KnownProxies.Add(IPAddress.Parse(known));
        return options;
    }

    /// <summary>The API gives data, not pages: a browser may not run, frame or guess anything in its answers. The API documentation is a page and is left out.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        // Written at the last moment: an error answer starts with empty headers.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=()";
            var path = context.Request.Path;
            if (path != "/api" && !path.StartsWithSegments("/api/index.html") && !path.StartsWithSegments("/swagger") && !IsDocumentPart(path))
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; sandbox";
            return Task.CompletedTask;
        });
        return next(context);
    });

    private static bool IsDocumentPart(PathString path) => path.StartsWithSegments("/api") && Path.HasExtension(path.Value) && path.Value!.Count(c => c == '/') == 2;

    /// <summary>Private pictures leave the API only as links: every answer property with <see cref="PrivateFileAttribute"/> is changed here.</summary>
    public static Action<JsonTypeInfo> PrivateLinks(IPrivateFileLinks links) => type =>
    {
        foreach (var property in type.Properties.Where(p => p.Get is not null && p.AttributeProvider?.IsDefined(typeof(PrivateFileAttribute), false) == true))
        {
            var read = property.Get!;
            property.Get = owner => read(owner) switch
            {
                string url => links.For(url),
                IReadOnlyList<string> urls => urls.Select(u => links.For(u)!).ToList(),
                var other => other
            };
        }
    };
}
