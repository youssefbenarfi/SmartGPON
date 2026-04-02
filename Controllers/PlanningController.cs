// ============================================================
// SmartGPON — Controllers/PlanningController.cs
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.Services;

namespace SmartGPON.Web.Controllers
{
    [Authorize]
    public class PlanningController : RbacControllerBase
    {
        private readonly PlanningZoneService _svc;
        private readonly INotificationService _notifSvc;

        public PlanningController(
            ApplicationDbContext db,
            IUserProjectAssignmentService assignments,
            IAuditLogService audit,
            PlanningZoneService svc,
            INotificationService notifSvc)
            : base(db, assignments, audit)
        {
            _svc      = svc;
            _notifSvc = notifSvc;
        }

        // ── GET /Planning ────────────────────────────────────
        public async Task<IActionResult> Index()
        {
            var ids = await GetAccessibleActiveProjetIdsAsync();

            var projets = await Db.Projets
                .Where(p => ids.Contains(p.Id))
                .OrderBy(p => p.Client.Nom).ThenBy(p => p.Nom)
                .Select(p => new { projetId = p.Id, projetNom = p.Nom,
                                   clientId = p.ClientId, clientNom = p.Client.Nom })
                .ToListAsync();

            var zones = await Db.Zones
                .Where(z => ids.Contains(z.ProjetId))
                .OrderBy(z => z.Nom)
                .Select(z => new { projetId = z.ProjetId, id = z.Id, nom = z.Nom })
                .ToListAsync();

            var zonesMap = zones.ToLookup(z => z.projetId, z => new { z.id, z.nom });

            var data = projets.Select(p => new {
                p.projetId, p.projetNom, p.clientId, p.clientNom,
                zones = zonesMap[p.projetId].ToList()
            }).ToList();

            ViewBag.PlanningData     = System.Text.Json.JsonSerializer.Serialize(data);
            ViewBag.GeminiConfigured = _svc.GeminiConfigured;
            return View();
        }

        // ── GET /Planning/GetZonesByProjet ────────────────────
        [HttpGet]
        public async Task<IActionResult> GetZonesByProjet(int projetId)
        {
            if (projetId <= 0) return Json(new List<object>());

            var accessibleIds = await AccessibleProjetIdsAsync();
            if (!accessibleIds.Contains(projetId)) return Json(new List<object>());

            var zones = await Db.Zones
                .Where(z => z.ProjetId == projetId)
                .OrderBy(z => z.Nom)
                .Select(z => new { id = z.Id, nom = z.Nom })
                .ToListAsync();
            return Json(zones);
        }

        // ── GET /Planning/LoadZoneCore ───────────────────────
        [HttpGet]
        public async Task<IActionResult> LoadZoneCore(int projetId, int zoneId)
        {
            var accessibleIds = await AccessibleProjetIdsAsync();
            if (!accessibleIds.Contains(projetId))
                return StatusCode(403, new { error = "acces_refuse", message = "Accès non autorisé à ce projet." });

            var zone = await Db.Zones.FirstOrDefaultAsync(z => z.Id == zoneId && z.ProjetId == projetId);
            if (zone == null) return NotFound();

            if (zone.DateDebut == null || zone.DateFin == null || zone.DateFin <= zone.DateDebut)
                return BadRequest(new {
                    error   = "dates_invalides",
                    message = "Cette zone n'a pas de dates de début/fin valides. Veuillez les configurer dans l'édition de la zone.",
                    zoneId
                });

            var result = await _svc.BuildCoreAsync(projetId, zoneId);
            if (result == null) return NotFound();

            return Json(result);
        }

        // ── GET /Planning/LoadZoneAnalytics (lazy) ───────────
        [HttpGet]
        public async Task<IActionResult> LoadZoneAnalytics(int planningId)
        {
            var result = await _svc.BuildAnalyticsAsync(planningId);
            return Json(result);
        }

        // ── POST /Planning/SaveGantt ─────────────────────────
        [HttpPost]
        [Authorize(Roles = "Superviseur,Membre")]
        public async Task<IActionResult> SaveGantt([FromBody] SaveGanttRequest req)
        {
            if (req.PlanningId <= 0 || string.IsNullOrWhiteSpace(req.GanttJson))
                return BadRequest();

            var planning = await Db.PlanningZones.FindAsync(req.PlanningId);

            var (ok, conflict, newToken) = await _svc.SaveGanttAsync(
                req.PlanningId, req.GanttJson, req.VersionToken);

            if (conflict)
                return Conflict(new { error = "conflict", message = "Planning modifié par quelqu'un d'autre.", currentToken = newToken });
            if (!ok)
                return NotFound();

            if (planning != null)
            {
                try
                {
                    var zone = await Db.Zones.FindAsync(planning.ZoneId);
                    var assignedUserIds = await Db.UserProjectAssignments
                        .Where(a => a.ZoneId == planning.ZoneId && a.IsActive && a.UserId != CurrentUserId)
                        .Select(a => a.UserId).Distinct().ToListAsync();
                    await _notifSvc.SendToManyAsync(assignedUserIds,
                        "Planning mis à jour",
                        $"Le planning Gantt de la zone \"{zone?.Nom ?? planning.ZoneId.ToString()}\" a été modifié.",
                        entityType: "Zone", entityId: planning.ZoneId);
                }
                catch { /* non bloquant */ }
            }

            return Json(new { success = true, newVersionToken = newToken });
        }

        // ── POST /Planning/SaveDescription ───────────────────
        [HttpPost]
        public async Task<IActionResult> SaveDescription([FromBody] SaveDescriptionRequest req)
        {
            if (req.PlanningId <= 0) return BadRequest();
            var ok = await _svc.SaveDescriptionAsync(req.PlanningId, req.Description ?? "");
            return ok ? Json(new { success = true }) : NotFound();
        }

        // ── POST /Planning/CallIa ─────────────────────────────
        [HttpPost]
        [Authorize(Roles = "Superviseur,Membre")]
        public async Task<IActionResult> CallIa([FromBody] CallIaRequest req)
        {
            if (req.PlanningId <= 0) return BadRequest();

            var (ok, error, result) = await _svc.CallIaAndComputeAsync(
                req.PlanningId,
                req.GanttBlocs ?? new(),
                req.Description ?? "");

            if (!ok && error != null && error.StartsWith("cooldown:"))
            {
                var min = error.Split(':')[1];
                return BadRequest(new { error = "cooldown", minutesRestantes = double.Parse(min) });
            }
            if (!ok) return NotFound();

            return Json(result);
        }

        // ── Helper privé ──────────────────────────────────────
        private async Task<List<int>> GetAccessibleActiveProjetIdsAsync()
        {
            var allAccessible = await AccessibleProjetIdsAsync();
            return await Db.Projets
                .Where(p => allAccessible.Contains(p.Id) && p.Statut != ProjetStatut.Termine)
                .Select(p => p.Id)
                .ToListAsync();
        }
    }

    // ── Request DTOs ─────────────────────────────────────────
    public class SaveGanttRequest
    {
        public int PlanningId { get; set; }
        public string? GanttJson { get; set; }
        public Guid VersionToken { get; set; }
    }

    public class SaveDescriptionRequest
    {
        public int PlanningId { get; set; }
        public string? Description { get; set; }
    }

    public class CallIaRequest
    {
        public int PlanningId { get; set; }
        public List<GanttBlocDto>? GanttBlocs { get; set; }
        public string? Description { get; set; }
    }
}
