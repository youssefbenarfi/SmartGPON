// ============================================================
// SmartGPON — Controllers/TodoController.cs
// Interface Todo Liste: progression projets/zones + RBAC
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    [Authorize]
    public class TodoController : RbacControllerBase
    {
        private readonly IProgressionService _prog;
        private readonly INotificationService _notifSvc;

        public TodoController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IProgressionService prog, INotificationService notifSvc)
            : base(db, a, au) { _prog = prog; _notifSvc = notifSvc; }

        // ── Calcul CanUpdate (A3) ────────────────────────────
        private async Task<bool> CanUpdateAsync()
        {
            if (IsVisiteur) return false;
            if (IsSuperviseur) return true;
            // Membre = ChefProjet ou TechDessin sur au moins un projet
            var hasWriteRole = await (from a in Db.UserProjectAssignments
                                      join u in Db.Users on a.UserId equals u.Id
                                      where a.UserId == CurrentUserId && a.IsActive &&
                                            (u.PosteType == PosteType.ChefProjet ||
                                             u.PosteType == PosteType.TechDessin)
                                      select a).AnyAsync();
            return hasWriteRole;
        }

        // ── Index ────────────────────────────────────────────
        public async Task<IActionResult> Index()
        {
            if (IsVisiteur) return Forbid();

            var canUpdate = await CanUpdateAsync();
            ViewBag.CanUpdate = canUpdate;

            // Charger clients pour combobox (réutilise HomeController pattern)
            var clients = await Db.Clients
                .Where(c => c.IsActive)
                .OrderBy(c => c.Nom)
                .Select(c => new { c.Id, c.Nom })
                .ToListAsync();
            ViewBag.Clients = clients;

            return View();
        }

        // ── GetTodoProjet (AJAX) ─────────────────────────────
        [HttpGet]
        public async Task<IActionResult> GetTodoProjet(int projetId)
        {
            if (IsVisiteur) return Forbid();
            if (projetId <= 0) return BadRequest();

            var projet = await Db.Projets.FindAsync(projetId);
            if (projet == null) return NotFound();

            var canUpdate = await CanUpdateAsync();

            // FIX1: auto-sync si TodoListesProjets vide (projets créés avant le système)
            if (!await Db.TodoListesProjets.AnyAsync(t => t.ProjetId == projetId))
                await _prog.SyncTodoProjet(projetId);

            var todos = await Db.TodoListesProjets
                .Include(t => t.Zone)
                .Where(t => t.ProjetId == projetId)
                .OrderBy(t => t.Zone.Nom)
                .ToListAsync();

            var vm = new TodoProjetVM
            {
                ProjetId = projet.Id,
                ProjetNom = projet.Nom,
                Progression = projet.Progression,
                Statut = projet.Statut,
                CanUpdate = canUpdate,
                Zones = todos.Select(t => new TodoZoneItemVM
                {
                    TodoId = t.Id,
                    ZoneId = t.ZoneId,
                    ZoneNom = t.Zone.Nom,
                    Progression = t.Zone.Progression,
                    Statut = t.Statut,
                    CanUpdate = canUpdate
                }).ToList()
            };
            return Json(vm);
        }

        // ── GetTodoZone (AJAX) ───────────────────────────────
        [HttpGet]
        public async Task<IActionResult> GetTodoZone(int zoneId)
        {
            if (IsVisiteur) return Forbid();
            if (zoneId <= 0) return BadRequest();

            var zone = await Db.Zones.FindAsync(zoneId);
            if (zone == null) return NotFound();

            var canUpdate = await CanUpdateAsync();

            // Sync + recalcul systématique à chaque ouverture de zone
            // → garantit que la progression en colonne gauche est toujours à jour,
            //   même si un changement d'état externe a eu lieu depuis la dernière visite.
            await _prog.SyncTodoZone(zoneId, triggerRecalc: true);

            // ── Charger les statuts Todo (équipements suivis uniquement) ──
            var todos = await Db.TodoListesZones
                .Where(t => t.ZoneId == zoneId)
                .ToListAsync();

            // Lookup rapide : (type, equipId) → todo entry
            var todoMap = todos.ToDictionary(t => (t.EquipementType, t.EquipementId));

            // ── Charger TOUS les équipements physiques de la zone ─────────
            // (IsTracked=true → dans todoMap, IsTracked=false → absent de todoMap → Pré-installé)
            var physical = new List<(EquipementType type, int id, string nom, bool isTracked)>();

            var olts = await Db.Olts
                .Where(o => o.ZoneId == zoneId)
                .Select(o => new { o.Id, o.Nom, o.IsTracked })
                .ToListAsync();
            physical.AddRange(olts.Select(o => (EquipementType.OLT, o.Id, o.Nom, o.IsTracked)));

            var fdts = await Db.Fdts
                .Where(f => f.Olt.ZoneId == zoneId)
                .Select(f => new { f.Id, f.Nom, f.IsTracked })
                .ToListAsync();
            physical.AddRange(fdts.Select(f => (EquipementType.FDT, f.Id, f.Nom, f.IsTracked)));

            var fats = await Db.Fats
                .Where(f => f.Fdt.Olt.ZoneId == zoneId)
                .Select(f => new { f.Id, f.Nom, f.IsTracked })
                .ToListAsync();
            physical.AddRange(fats.Select(f => (EquipementType.FAT, f.Id, f.Nom, f.IsTracked)));

            var bpis = await Db.Bpis
                .Where(b => b.Fdt.Olt.ZoneId == zoneId)
                .Select(b => new { b.Id, b.Nom, b.IsTracked })
                .ToListAsync();
            physical.AddRange(bpis.Select(b => (EquipementType.BPI, b.Id, b.Nom, b.IsTracked)));

            var boitiers = await Db.BoitiersEtage
                .Where(be => be.Bpi.Fdt.Olt.ZoneId == zoneId)
                .Select(be => new { be.Id, be.Nom, be.IsTracked })
                .ToListAsync();
            physical.AddRange(boitiers.Select(be => (EquipementType.BoitierEtage, be.Id, be.Nom, be.IsTracked)));

            var fibres = await Db.Fibres
                .Where(f => f.ZoneId == zoneId)
                .Select(f => new { f.Id, f.Nom, f.IsTracked })
                .ToListAsync();
            physical.AddRange(fibres.Select(f => (EquipementType.Fibre, f.Id, f.Nom, f.IsTracked)));

            // ── Fusion : physical → ViewModel ────────────────────────────
            var entites = physical
                .OrderBy(e => e.type == EquipementType.Fibre ? int.MaxValue : (int)e.type).ThenBy(e => e.nom)
                .Select(e =>
                {
                    var todo = todoMap.GetValueOrDefault((e.type, e.id));
                    return new TodoEntiteVM
                    {
                        TodoId    = todo?.Id ?? 0,
                        Type      = e.type,
                        Nom       = e.nom,
                        Statut    = todo?.Statut ?? TacheStatut.NonFait,
                        IsOlt     = e.type == EquipementType.OLT,
                        IsTracked = e.isTracked,   // false → badge Pré-installé côté JS
                        CanUpdate = canUpdate
                    };
                }).ToList();

            // Progression calculée directement depuis todos (évite zone.Progression stale)
            var termine = todos.Count(t => t.Statut == TacheStatut.Termine);
            var vmProgression = todos.Count > 0
                ? Math.Round((decimal)termine / todos.Count * 100, 2)
                : 0m;

            // Mise à jour silencieuse de zone.Progression en DB si stale
            // (sans appel RecalcZoneProgression pour ne pas révoquer le statut forcé)
            if (zone.Progression != vmProgression)
            {
                zone.Progression = vmProgression;
                await Db.SaveChangesAsync();
            }

            var vm = new TodoZoneVM
            {
                ZoneId      = zone.Id,
                ZoneNom     = zone.Nom,
                Progression = vmProgression,
                CanUpdate   = canUpdate,
                Entites     = entites
            };
            return Json(vm);
        }

        // ── UpdateStatutProjet (AJAX POST) ───────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatutProjet(int id, TacheStatut statut)
        {
            if (!await CanUpdateAsync()) return Forbid();

            var todo = await Db.TodoListesProjets
                .Include(t => t.Zone)
                .FirstOrDefaultAsync(t => t.Id == id);
            if (todo == null) return NotFound();

            if (statut == TacheStatut.Termine)
            {
                // REV4 — Cascade Absolu : forcer Terminé = terminer TOUS les équipements
                // → progression monte mécaniquement à 100% → statut zone = Terminé
                await _prog.ForceTerminerZone(todo.ZoneId);
            }
            else
            {
                // Passage à EnCours / NonFait : on force juste le chip de la zone
                // sans cascade sur les équipements
                todo.Statut    = statut;
                todo.UpdatedAt = DateTime.UtcNow;
                await Db.SaveChangesAsync();
                await _prog.RecalcProjetProgression(todo.ProjetId, fromEquipmentChange: false);
            }

            var zone = await Db.Zones.FindAsync(todo.ZoneId);
            try
            {
                var assignedUserIds = await Db.UserProjectAssignments
                    .Where(a => a.ZoneId == todo.ZoneId && a.IsActive && a.UserId != CurrentUserId)
                    .Select(a => a.UserId).Distinct().ToListAsync();
                await _notifSvc.SendToManyAsync(assignedUserIds,
                    "Statut zone mis à jour",
                    $"La zone \"{zone?.Nom ?? todo.ZoneId.ToString()}\" a changé de statut.",
                    entityType: "Zone", entityId: todo.ZoneId);
            }
            catch { /* non bloquant */ }
            return Json(new { success = true, progression = zone?.Progression ?? 0m });
        }

        // ── UpdateStatutZone (AJAX POST) ─────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatutZone(int id, TacheStatut statut)
        {
            if (!await CanUpdateAsync()) return Forbid();

            var todo = await Db.TodoListesZones.FindAsync(id);
            if (todo == null) return NotFound();

            todo.Statut = statut;
            todo.UpdatedAt = DateTime.UtcNow;
            await Db.SaveChangesAsync();
            // fromEquipmentChange=false : action utilisateur (coche manuelle)
            await _prog.RecalcZoneProgression(todo.ZoneId, fromEquipmentChange: false);

            var zone = await Db.Zones.FindAsync(todo.ZoneId);
            return Json(new { success = true, progression = zone?.Progression ?? 0m });
        }
    }
}
