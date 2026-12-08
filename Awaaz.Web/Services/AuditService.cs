using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Microsoft.AspNetCore.Http;

namespace Awaaz.Web.Services;

public interface IAuditService
{
    void Add(string action, string entityType, Guid entityId, string summary, ClaimsPrincipal? actor);
}

public sealed class AuditService(ApplicationDbContext db, IHttpContextAccessor httpContextAccessor) : IAuditService
{
    public void Add(string action, string entityType, Guid entityId, string summary, ClaimsPrincipal? actor)
    {
        var actorValue = actor?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = Guid.TryParse(actorValue, out var actorId) ? actorId : null,
            Action = Limit(action, 100),
            EntityType = Limit(entityType, 100),
            EntityId = entityId,
            Summary = Limit(summary, 4000),
            CorrelationId = Limit(httpContextAccessor.HttpContext?.TraceIdentifier, 100),
            CreatedAtUtc = DateTime.UtcNow
        });
    }

    private static string Limit(string? value, int length) =>
        string.IsNullOrWhiteSpace(value) ? "Unspecified" : value.Trim()[..Math.Min(value.Trim().Length, length)];
}
