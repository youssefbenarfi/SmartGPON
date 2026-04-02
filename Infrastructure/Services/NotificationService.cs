// ============================================================
// SmartGPON — Infrastructure/Services/NotificationService.cs
// ============================================================
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartGPON.Core.Entities;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;

namespace SmartGPON.Infrastructure.Services
{
    public class NotificationService : INotificationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<NotificationService> _log;

        public NotificationService(ApplicationDbContext db, ILogger<NotificationService> log)
        { _db = db; _log = log; }

        // ── SendAsync ───────────────────────────────────────────
        public async Task SendAsync(string userId, string title, string message,
                                    string? entityType = null, int? entityId = null,
                                    bool isAcknowledgement = false)
        {
            try
            {
                var isActive = await _db.Users.AnyAsync(u => u.Id == userId && u.IsActive);
                if (!isActive) return;

                _db.Notifications.Add(new Notification
                {
                    UserId            = userId,
                    Title             = title,
                    Message           = message,
                    EntityType        = entityType,
                    EntityId          = entityId,
                    IsAcknowledgement = isAcknowledgement,
                    CreatedAt         = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
            }
            catch (Exception ex) { _log.LogError(ex, "SendAsync error"); throw; }
        }

        // ── SendToManyAsync ─────────────────────────────────────
        public async Task SendToManyAsync(IEnumerable<string> userIds, string title, string message,
                                          string? entityType = null, int? entityId = null)
        {
            try
            {
                var activeIds = await _db.Users
                    .Where(u => userIds.Contains(u.Id) && u.IsActive)
                    .Select(u => u.Id)
                    .ToListAsync();

                if (activeIds.Count == 0) return;

                _db.Notifications.AddRange(activeIds.Select(uid => new Notification
                {
                    UserId     = uid,
                    Title      = title,
                    Message    = message,
                    EntityType = entityType,
                    EntityId   = entityId,
                    CreatedAt  = DateTime.UtcNow
                }));
                await _db.SaveChangesAsync();
            }
            catch (Exception ex) { _log.LogError(ex, "SendToManyAsync error"); throw; }
        }

        // ── GetUnreadAsync ──────────────────────────────────────
        public async Task<List<Notification>> GetUnreadAsync(string userId)
        {
            try
            {
                return await _db.Notifications
                    .Where(n => n.UserId == userId && !n.IsRead)
                    .OrderByDescending(n => n.CreatedAt)
                    .ToListAsync();
            }
            catch (Exception ex) { _log.LogError(ex, "GetUnreadAsync error"); throw; }
        }

        // ── GetRecentAsync ──────────────────────────────────────
        public async Task<List<Notification>> GetRecentAsync(string userId, int count = 20)
        {
            try
            {
                return await _db.Notifications
                    .Where(n => n.UserId == userId)
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(count)
                    .ToListAsync();
            }
            catch (Exception ex) { _log.LogError(ex, "GetRecentAsync error"); throw; }
        }

        // ── MarkAsReadAsync ─────────────────────────────────────
        public async Task MarkAsReadAsync(int notificationId, string userId)
        {
            try
            {
                var n = await _db.Notifications.FindAsync(notificationId);
                if (n == null || n.UserId != userId) return;

                n.IsRead = true;
                n.ReadAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                // Accusé de réception vers les Chefs de projet (uniquement pour les notifications d'assignment non-acknowledgement)
                if (!n.IsAcknowledgement && n.EntityType == "Assignment" && n.EntityId != null)
                {
                    var assignment = await _db.UserProjectAssignments
                        .FirstOrDefaultAsync(a => a.Id == n.EntityId);

                    if (assignment == null) return;

                    var chefIds = await (
                        from a in _db.UserProjectAssignments
                        join u in _db.Users on a.UserId equals u.Id
                        where a.ProjetId == assignment.ProjetId
                           && a.IsActive
                           && u.PosteType == PosteType.ChefProjet
                           && u.IsActive
                        select u.Id
                    ).Distinct().ToListAsync();

                    var adminIds = await _db.Users
                        .Where(u => u.PosteType == PosteType.Administrateur && u.IsActive)
                        .Select(u => u.Id).ToListAsync();

                    var recipients = chefIds.Union(adminIds).Distinct();

                    foreach (var recipientId in recipients)
                    {
                        await SendAsync(
                            recipientId,
                            "Notification lue",
                            $"L'utilisateur a lu la notification d'affectation #{n.EntityId}.",
                            isAcknowledgement: true);
                    }
                }
            }
            catch (Exception ex) { _log.LogError(ex, "MarkAsReadAsync error"); throw; }
        }

        // ── MarkAllAsReadAsync ──────────────────────────────────
        public async Task MarkAllAsReadAsync(string userId)
        {
            try
            {
                await _db.Notifications
                    .Where(n => n.UserId == userId && !n.IsRead)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(n => n.IsRead, true)
                        .SetProperty(n => n.ReadAt, DateTime.UtcNow));
            }
            catch (Exception ex) { _log.LogError(ex, "MarkAllAsReadAsync error"); throw; }
        }

        // ── GetUnreadCountAsync ─────────────────────────────────
        public async Task<int> GetUnreadCountAsync(string userId)
        {
            try
            {
                return await _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead);
            }
            catch (Exception ex) { _log.LogError(ex, "GetUnreadCountAsync error"); throw; }
        }
    }
}
