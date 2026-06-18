using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;

namespace EyeCareEHR.Web.Middleware
{
    /// <summary>Logs all PHI-route access to the HIPAA audit trail.</summary>
    public class HipaaAuditMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<HipaaAuditMiddleware> _log;

        private static readonly HashSet<string> _phiPrefixes = new(StringComparer.OrdinalIgnoreCase)
            { "/patient", "/exam", "/imaging", "/billing", "/api/patients", "/api/clinicalnotes" };

        public HipaaAuditMiddleware(RequestDelegate next, ILogger<HipaaAuditMiddleware> log)
        { _next = next; _log = log; }

        public async Task InvokeAsync(HttpContext ctx, EyeCareDbContext db)
        {
            var path  = ctx.Request.Path.Value ?? "";
            var isPhi = _phiPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            if (isPhi && ctx.User.Identity?.IsAuthenticated == true)
            {
                var uid  = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anon";
                var name = ctx.User.FindFirstValue(ClaimTypes.Name) ?? "unknown";
                try
                {
                    db.AuditLogs.Add(new AuditLog
                    {
                        UserId = uid, UserName = name,
                        Action = $"HTTP {ctx.Request.Method}",
                        EntityType = "HTTP", EntityId = path,
                        Module = DetermineModule(path),
                        IpAddress = ctx.Connection.RemoteIpAddress?.ToString(),
                        IsPhiAccess = true, Severity = "Info",
                        Timestamp = DateTime.UtcNow
                    });
                    await db.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Audit log write failed (non-fatal)");
                }
            }

            await _next(ctx);
        }

        private static string DetermineModule(string path) => path.ToLower() switch
        {
            var p when p.Contains("patient")              => "PatientManagement",
            var p when p.Contains("exam") || p.Contains("clinical") => "ClinicalDocumentation",
            var p when p.Contains("billing") || p.Contains("claim") => "Billing",
            var p when p.Contains("imaging")              => "Imaging",
            var p when p.Contains("appointment")          => "Scheduling",
            _ => "General"
        };
    }

    /// <summary>Resolves the current tenant (practice) from JWT claim.</summary>
    public class TenantMiddleware
    {
        private readonly RequestDelegate _next;
        public TenantMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(HttpContext ctx)
        {
            var claim = ctx.User.FindFirstValue("PracticeId");
            if (Guid.TryParse(claim, out var pid))
                ctx.Items["PracticeId"] = pid;
            await _next(ctx);
        }
    }
}
