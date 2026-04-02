using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    [Authorize]
    public class NotificationsController : RbacControllerBase
    {
        private readonly INotificationService _notifSvc;

        public NotificationsController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au,
                                       INotificationService notifSvc)
            : base(db, a, au)
        {
            _notifSvc = notifSvc;
        }

        // ── Index ────────────────────────────────────────────
        public async Task<IActionResult> Index()
        {
            var notifications = await _notifSvc.GetRecentAsync(CurrentUserId, 50);
            var items = notifications.Select(MapToVm).ToList();
            var vm = new NotificationsIndexVM
            {
                Items = items,
                UnreadCount = items.Count(n => !n.IsRead)
            };
            return View(vm);
        }

        // ── GetRecent — popup cloche (AJAX GET) ──────────────
        [HttpGet]
        public async Task<IActionResult> GetRecent()
        {
            var notifications = await _notifSvc.GetRecentAsync(CurrentUserId, 20);
            var list = notifications.Select(MapToVm).ToList();
            return Json(list);
        }

        // ── MarkAllRead (POST) ────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead()
        {
            await _notifSvc.MarkAllAsReadAsync(CurrentUserId);

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = true });

            return RedirectToAction(nameof(Index));
        }

        // ── MarkRead (POST) ───────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkRead(int id)
        {
            await _notifSvc.MarkAsReadAsync(id, CurrentUserId);
            return Json(new { success = true });
        }

        // ── Greet (POST) ──────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Greet(string targetUserId)
        {
            bool alreadyGreeted = await Db.Greetings
                .AnyAsync(g => g.FromUserId == CurrentUserId && g.ToUserId == targetUserId);

            if (alreadyGreeted)
                return Json(new { success = false, message = "Vous avez déjà salué cet utilisateur." });

            Db.Greetings.Add(new SmartGPON.Core.Entities.Greeting
            {
                FromUserId = CurrentUserId,
                ToUserId   = targetUserId,
                GreetedAt  = DateTime.UtcNow
            });
            await Db.SaveChangesAsync();

            var greeter = await Db.Users.FindAsync(CurrentUserId);
            await _notifSvc.SendAsync(
                targetUserId,
                "Nouveau salut !",
                $"{greeter?.FirstName} {greeter?.LastName} vous souhaite la bienvenue !",
                entityType: $"User:{CurrentUserId}");

            return Json(new { success = true });
        }

        // ── UnreadCount (GET) ─────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> UnreadCount()
        {
            return Json(new { count = await _notifSvc.GetUnreadCountAsync(CurrentUserId) });
        }

        // ── Helper de mapping ────────────────────────────────
        private static NotifPopupVM MapToVm(SmartGPON.Core.Entities.Notification n)
        {
            bool hasGreetButton = n.EntityType != null && n.EntityType.StartsWith("User:");
            string? greetTargetUserId = hasGreetButton
                ? n.EntityType!.Substring("User:".Length)
                : null;

            return new NotifPopupVM
            {
                Id                = n.Id,
                Title             = n.Title,
                Message           = n.Message,
                EntityType        = n.EntityType,
                EntityId          = n.EntityId,
                IsRead            = n.IsRead,
                IsAcknowledgement = n.IsAcknowledgement,
                CreatedAt         = n.CreatedAt,
                HasGreetButton    = hasGreetButton,
                GreetTargetUserId = greetTargetUserId
            };
        }
    }
}
