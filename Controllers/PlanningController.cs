// ============================================================
// SmartGPON — Controllers/PlanningController.cs
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Enums;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.Services;

namespace SmartGPON.Web.Controllers
{
    [Authorize]
    public class PlanningController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly PlanningZoneService _svc;
        private readonly UserManager<ApplicationUser> _userManager;

        public PlanningController(
            ApplicationDbContext db,
            PlanningZoneService svc,
            UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _svc = svc;
            _userManager = userManager;
        }

        // ── GET /Planning ────────────────────────────────────
        public async Task<IActionResult> Index()
        {
            var ids = await GetAccessibleActiveProjetIdsAsync();

            var projets = await _db.Projets
                .Where(p => ids.Contains(p.Id))
                .OrderBy(p => p.Client.Nom).ThenBy(p => p.Nom)
                .Select(p => new { projetId = p.Id, projetNom = p.Nom,
                                   clientId = p.ClientId, clientNom = p.Client.Nom })
                .ToListAsync();

            var zones = await _db.Zones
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

            var userId = _userManager.GetUserId(User) ?? "";
            bool hasAccess = User.IsInRole("Superviseur") ||
                await _db.UserProjectAssignments.AnyAsync(
                    a => a.UserId == userId && a.ProjetId == projetId && a.IsActive);
            if (!hasAccess) return Json(new List<object>());

            var zones = await _db.Zones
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
            var userId = _userManager.GetUserId(User) ?? "";
            bool hasAccess = User.IsInRole("Superviseur") ||
                await _db.UserProjectAssignments.AnyAsync(
                    a => a.UserId == userId && a.ProjetId == projetId && a.IsActive);
            if (!hasAccess)
                return StatusCode(403, new { error = "acces_refuse", message = "Accès non autorisé à ce projet." });

            var zone = await _db.Zones.FirstOrDefaultAsync(z => z.Id == zoneId && z.ProjetId == projetId);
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

            var (ok, conflict, newToken) = await _svc.SaveGanttAsync(
                req.PlanningId, req.GanttJson, req.VersionToken);

            if (conflict)
                return Conflict(new { error = "conflict", message = "Planning modifié par quelqu'un d'autre.", currentToken = newToken });
            if (!ok)
                return NotFound();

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
            if (User.IsInRole("Superviseur"))
                return await _db.Projets
                    .Where(p => p.Statut != ProjetStatut.Termine)
                    .Select(p => p.Id)
                    .ToListAsync();

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return new List<int>();

            return await _db.UserProjectAssignments
                .Where(a => a.UserId == user.Id
                         && a.IsActive
                         && a.Projet.Statut != ProjetStatut.Termine)
                .Select(a => a.ProjetId)
                .Distinct()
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
