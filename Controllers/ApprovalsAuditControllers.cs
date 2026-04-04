// ============================================================
// SmartGPON — Controllers/ApprovalsAuditControllers.cs
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    // ── Approvals ───────────────────────────────────────────
    [Authorize]
    public class ApprovalsController : RbacControllerBase
    {
        private readonly IApprovalService _approvals;
        private readonly INotificationService _notifSvc;
        public ApprovalsController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IApprovalService approvals, INotificationService notifSvc)
            : base(db, a, au)
        { _approvals = approvals; _notifSvc = notifSvc; }

        public async Task<IActionResult> Index()
        {
            var all = await _approvals.GetAllAsync();
            var list = all.Select(r => new ApprovalRequestDisplayVM
            {
                Id = r.Id, ProjetId = r.ProjetId, ProjetNom = r.Projet?.Nom ?? "",
                RequestedByUserId = r.RequestedByUserId,
                TargetType = r.TargetType, ActionType = r.ActionType, Status = r.Status,
                Commentaire = r.Commentaire
            }).ToList();
            return View(list);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, string? commentaire)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var req = await Db.ApprovalRequests.FindAsync(id);
            await _approvals.ApproveAsync(id, commentaire);
            try
            {
                if (req != null)
                {
                    var msg = "Votre demande a été approuvée.";
                    if (!string.IsNullOrWhiteSpace(commentaire))
                        msg += $" Commentaire : {commentaire}";
                    await _notifSvc.SendAsync(req.RequestedByUserId,
                        "Demande approuvée", msg,
                        entityType: "Approval", entityId: req.Id);
                }
            }
            catch { /* non bloquant */ }
            TempData["Success"] = "Demande approuvée.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? commentaire)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var req = await Db.ApprovalRequests.FindAsync(id);
            await _approvals.RejectAsync(id, commentaire);
            try
            {
                if (req != null)
                {
                    var msg = "Votre demande a été rejetée.";
                    if (!string.IsNullOrWhiteSpace(commentaire))
                        msg += $" Commentaire : {commentaire}";
                    await _notifSvc.SendAsync(req.RequestedByUserId,
                        "Demande rejetée", msg,
                        entityType: "Approval", entityId: req.Id);
                }
            }
            catch { /* non bloquant */ }
            TempData["Success"] = "Demande rejetée.";
            return RedirectToAction(nameof(Index));
        }
    }

    // ── AuditLogs ───────────────────────────────────────────
    [Authorize]
    public class AuditLogsController : RbacControllerBase
    {
        private const int PageSize = 50;

        public AuditLogsController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au)
            : base(db, a, au) { }

        // FIX 1 — Paramètre renommé de `action` en `actionType` pour éviter le conflit
        //         avec la valeur de route {action} injectée automatiquement par ASP.NET Core.
        public async Task<IActionResult> Index(
            int? projetId,
            string? actionType,   // ← était `string? action` — conflit résolu
            string? entity,
            string? tech,
            string? from,
            string? to,
            int page = 1)
        {
            var q = Db.AuditLogs.AsQueryable();

            // ── FIX 2 — Sécurité RBAC ───────────────────────────────────────
            // Un Membre ne doit voir que les logs des projets auxquels il a accès.
            // Sans ce filtre, la page exposait l'intégralité du journal à tous les rôles.
            if (IsMembre)
            {
                var projetsAutorises = await AccessibleProjetIdsAsync();
                q = q.Where(l => l.ProjetId.HasValue && projetsAutorises.Contains(l.ProjetId.Value));
            }

            // Filtre optionnel sur un projet spécifique (tous les rôles)
            if (projetId.HasValue)
                q = q.Where(l => l.ProjetId == projetId.Value);

            // Filtre type d'action (FIX 1 : utilise maintenant `actionType`)
            if (!string.IsNullOrEmpty(actionType))
                q = q.Where(l => l.ActionType != null && l.ActionType.ToLower().Contains(actionType.ToLower()));

            if (!string.IsNullOrEmpty(entity))
                q = q.Where(l => l.EntityType != null && l.EntityType.ToLower().Contains(entity.ToLower()));

            // ── FIX 3 — Recherche Technicien ────────────────────────────────
            // Si l'utilisateur tape un nom complet (ex: "Jean Dupont"), on découpe
            // la saisie et on cherche chaque fragment dans Prenom ET Nom séparément,
            // dans les deux ordres possibles (Prénom Nom ou Nom Prénom).
            if (!string.IsNullOrEmpty(tech))
            {
                var parts = tech.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length >= 2)
                {
                    // Cas multi-mots : "Jean Dupont" → cherche (Prenom=Jean ET Nom=Dupont)
                    //                                    OU (Nom=Jean ET Prenom=Dupont)
                    var p0 = parts[0].ToLower();
                    var p1 = parts[1].ToLower();
                    q = q.Where(l =>
                        (l.PrenomTech != null && l.NomTech != null &&
                         l.PrenomTech.ToLower().Contains(p0) && l.NomTech.ToLower().Contains(p1))
                        ||
                        (l.NomTech != null && l.PrenomTech != null &&
                         l.NomTech.ToLower().Contains(p0) && l.PrenomTech.ToLower().Contains(p1))
                    );
                }
                else
                {
                    // Cas mono-mot : recherche dans Nom OU Prénom comme avant
                    var t = tech.ToLower();
                    q = q.Where(l =>
                        (l.NomTech != null && l.NomTech.ToLower().Contains(t)) ||
                        (l.PrenomTech != null && l.PrenomTech.ToLower().Contains(t)));
                }
            }

            // Dates saisies via <input type="date"> sont en UTC (YYYY-MM-DD).
            // DateTimeKind.Utc explicite pour comparer correctement avec OccurredAt (UTC).
            if (DateTime.TryParse(from, out var dateFrom))
                q = q.Where(l => l.OccurredAt >= DateTime.SpecifyKind(dateFrom, DateTimeKind.Utc));
            if (DateTime.TryParse(to, out var dateTo))
                q = q.Where(l => l.OccurredAt < DateTime.SpecifyKind(dateTo.AddDays(1), DateTimeKind.Utc));

            // ── FIX 4 — Pagination ──────────────────────────────────────────
            // Remplacement du Take(200) arbitraire par une pagination propre.
            var totalCount = await q.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);

            // Bornes de sécurité sur `page`
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var logs = await q
                .OrderByDescending(l => l.OccurredAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            var list = logs.Select(l => new AuditLogDisplayVM
            {
                Id = l.Id, UserId = l.UserId, ProjetId = l.ProjetId,
                ActionType = l.ActionType, EntityType = l.EntityType, EntityId = l.EntityId,
                NomTech = l.NomTech, PrenomTech = l.PrenomTech,
                Description = l.Description, OccurredAt = l.OccurredAt
            }).ToList();

            // Persistance des valeurs de filtre dans le formulaire
            ViewBag.FilterActionType = actionType;  // ← renommé (était FilterAction)
            ViewBag.FilterEntity     = entity;
            ViewBag.FilterTech       = tech;
            ViewBag.FilterFrom       = from;
            ViewBag.FilterTo         = to;
            ViewBag.TotalCount       = totalCount;
            ViewBag.CurrentPage      = page;
            ViewBag.TotalPages       = totalPages;
            ViewBag.PageSize         = PageSize;

            return View(list);
        }
    }
}
