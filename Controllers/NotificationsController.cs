using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    [Authorize]
    public class NotificationsController : RbacControllerBase
    {
        public NotificationsController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au)
            : base(db, a, au) { }

        public async Task<IActionResult> Index()
        {
            var logs = await Audit.GetLogsAsync(pageSize: 30);
            var list = logs.Select(l => new AuditLogDisplayVM
            {
                Id = l.Id, UserId = l.UserId, ProjetId = l.ProjetId,
                ActionType = l.ActionType, EntityType = l.EntityType, EntityId = l.EntityId,
                NomTech = l.NomTech, PrenomTech = l.PrenomTech,
                Description = l.Description, OccurredAt = l.OccurredAt
            }).ToList();
            return View(list);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult MarkAllRead()
        {
            TempData["Success"] = "Toutes les notifications ont été marquées comme lues.";
            return RedirectToAction(nameof(Index));
        }

        // ── GetRecent — popup cloche (AJAX GET) ──────────────
        [HttpGet]
        public async Task<IActionResult> GetRecent()
        {
            var logs = await Audit.GetLogsAsync(pageSize: 30);
            var vms = logs.Select(l => new NotifPopupVM
            {
                Id = l.Id,
                ActionType = l.ActionType ?? string.Empty,
                EntityType = l.EntityType ?? string.Empty,
                Description = l.Description ?? string.Empty,
                OccurredAt = l.OccurredAt,
                NomTech = string.IsNullOrWhiteSpace(l.NomTech) ? null :
                          $"{l.PrenomTech} {l.NomTech}".Trim()
            }).ToList();
            return Json(vms);
        }
    }
}
