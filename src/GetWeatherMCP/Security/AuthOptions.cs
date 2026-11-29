using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace GetWeatherMCP.Security;

/// <summary>Entra ID bearer-token validation for the MCP endpoint.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";
    public const string PolicyName = "McpInvoker";

    public bool Enabled { get; set; } = true;

    /// <summary>Entra tenant (directory) ID that issues tokens.</summary>
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Application (client) ID of this server's app registration; the audience is its ID or api://ID.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>App role the calling identity (the Foundry project managed identity) must hold.</summary>
    public string RequiredRole { get; set; } = "Mcp.Invoke";

    internal void EnsureValid()
    {
        if (!Guid.TryParse(TenantId, out _) || !Guid.TryParse(ClientId, out _))
        {
            throw new ValidationException(
                $"'{SectionName}:TenantId' and '{SectionName}:ClientId' must be GUIDs when '{SectionName}:Enabled' is true.");
        }
    }

    internal void Configure(JwtBearerOptions options)
    {
        options.Authority = $"https://login.microsoftonline.com/{TenantId}/v2.0";
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAudiences = [ClientId, $"api://{ClientId}"],
            // Managed identity tokens can be v1 (sts.windows.net) or v2 depending on the app's accessTokenAcceptedVersion.
            ValidIssuers = [$"https://login.microsoftonline.com/{TenantId}/v2.0", $"https://sts.windows.net/{TenantId}/"],
            RoleClaimType = "roles",
        };
    }
}
