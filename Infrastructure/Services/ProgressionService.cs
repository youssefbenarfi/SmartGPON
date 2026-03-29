// ============================================================
// SmartGPON — Infrastructure/Services/ProgressionService.cs
// Gestion de la progression Projets/Zones + Todo Listes
// Zéro migration EF · colonnes créées par DatabaseInitializer
// ============================================================
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Entities;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;

namespace SmartGPON.Infrastructure.Services
{
    public class ProgressionService : IProgressionService
    {
        private readonly ApplicationDbContext _db;
        private readonly IAuditLogService _audit;

        public ProgressionService(ApplicationDbContext db, IAuditLogService audit)
        {
            _db = db;
            _audit = audit;
        }

        // ── Helpers ZoneId ──────────────────────────────────
        public async Task<int> ZoneIdFromOlt(int oltId)
        {
            var olt = await _db.Olts.FindAsync(oltId);
            return olt?.ZoneId ?? 0;
        }

        public async Task<int> ZoneIdFromFdt(int fdtId)
        {
            var fdt = await _db.Fdts
                .Include(f => f.Olt)
                .FirstOrDefaultAsync(f => f.Id == fdtId);
            return fdt?.Olt?.ZoneId ?? 0;
        }

        public async Task<int> ZoneIdFromBpi(int bpiId)
        {
            var bpi = await _db.Bpis
                .Include(b => b.Fdt).ThenInclude(f => f.Olt)
                .FirstOrDefaultAsync(b => b.Id == bpiId);
            return bpi?.Fdt?.Olt?.ZoneId ?? 0;
        }

        // ── Recalcul Progression Zone ────────────────────────
        public async Task RecalcZoneProgression(int zoneId, bool fromEquipmentChange = false)
        {
            if (zoneId <= 0) return;

            // SyncTodoZone garantit que seuls les équipements IsTracked=true sont en DB
            var todos = await _db.TodoListesZones
                .Where(t => t.ZoneId == zoneId)
                .ToListAsync();

            decimal progression = 0;
            if (todos.Count > 0)
            {
                var termine = todos.Count(t => t.Statut == TacheStatut.Termine);
                progression = Math.Round((decimal)termine / todos.Count * 100, 2);
            }

            var zone = await _db.Zones.FindAsync(zoneId);
            if (zone == null) return;

            zone.Progression = progression;

            // ── Logique statut Zone (REV4 — Cascade Absolu) ─────────────
            // Une zone Terminée = toujours 100%. Pas de forçage < 100%.
            // Pas de guard fromEquipmentChange nécessaire.
            var todoProjet = await _db.TodoListesProjets
                .FirstOrDefaultAsync(t => t.ZoneId == zoneId);

            if (todoProjet != null)
            {
                if (progression >= 100m)
                {
                    // Règle 1 — Auto-Terminé : progression 100% → Terminé
                    if (todoProjet.Statut != TacheStatut.Termine)
                    {
                        todoProjet.Statut    = TacheStatut.Termine;
                        todoProjet.UpdatedAt = DateTime.UtcNow;
                        await _audit.LogAsync(
                            null, zone.ProjetId, "AutoTermine", "Zone", zoneId,
                            $"Progression 100% → Statut = Terminé automatiquement: {zone.Nom}");
                    }
                }
                else if (todoProjet.Statut == TacheStatut.Termine)
                {
                    // Règle 2 — Réversion naturelle : progression < 100% et zone était Terminée
                    //           (ajout d'équipement ou décochage de tâche)
                    //           → impossible d'être Terminé sous 100% en REV4.
                    todoProjet.Statut    = TacheStatut.EnCours;
                    todoProjet.UpdatedAt = DateTime.UtcNow;
                    await _audit.LogAsync(
                        null, zone.ProjetId, "StatutChange", "Zone", zoneId,
                        $"Progression sous 100% → Réversion EnCours: {zone.Nom}");
                }
            }

            await _db.SaveChangesAsync();
            await RecalcProjetProgression(zone.ProjetId, fromEquipmentChange);
        }

        // ── Force Terminer Zone (Cascade Absolu REV4) ─────────
        // Met TOUS les équipements (TodoListesZones) de la zone
        // à TacheStatut.Termine, puis recalcule. Cela amène
        // mécaniquement la progression à 100% et le statut Zone à Terminé.
        public async Task ForceTerminerZone(int zoneId)
        {
            if (zoneId <= 0) return;

            var todos = await _db.TodoListesZones
                .Where(t => t.ZoneId == zoneId)
                .ToListAsync();

            foreach (var t in todos)
            {
                t.Statut    = TacheStatut.Termine;
                t.UpdatedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync();

            // Recalcul de la progression (sera 100%) et du statut zone
            await RecalcZoneProgression(zoneId, fromEquipmentChange: false);
        }

        // ── Recalcul Progression Projet (REV4) ───────────────
        public async Task RecalcProjetProgression(int projetId, bool fromEquipmentChange = false)
        {
            if (projetId <= 0) return;

            var zones = await _db.Zones
                .Where(z => z.ProjetId == projetId)
                .ToListAsync();

            decimal progression = 0;
            if (zones.Count > 0)
                progression = Math.Round(zones.Average(z => z.Progression), 2);

            var projet = await _db.Projets.FindAsync(projetId);
            if (projet == null) return;

            projet.Progression = progression;

            // Logique statut bidirectionnelle Projet (REV4 — Cascade Absolu)
            // Un projet Terminé = toujours 100%. Pas de forçage < 100%.
            if (progression >= 100m)
            {
                if (projet.Statut != ProjetStatut.Termine)
                {
                    projet.Statut = ProjetStatut.Termine;
                    await _db.SaveChangesAsync();
                    await _audit.LogAsync(
                        null, projetId, "AutoTermine", "Projet", projetId,
                        $"Progression 100% → Statut = Terminé automatiquement: {projet.Nom}");
                    return;
                }
            }
            else if (projet.Statut == ProjetStatut.Termine)
            {
                // Règle 2 — Réversion naturelle : progression < 100% et projet était Terminé
                projet.Statut = ProjetStatut.EnCours;
                await _db.SaveChangesAsync();
                await _audit.LogAsync(
                    null, projetId, "StatutChange", "Projet", projetId,
                    $"Progression sous 100% → Réversion EnCours: {projet.Nom}");
                return;
            }

            await _db.SaveChangesAsync();
        }

        // ── SyncTodoZone ─────────────────────────────────────
        public async Task SyncTodoZone(int zoneId, bool triggerRecalc = true)
        {
            if (zoneId <= 0) return;

            var existantes = await _db.TodoListesZones
                .Where(t => t.ZoneId == zoneId)
                .ToListAsync();

            // Construire la liste attendue des équipements
            var attendus = new List<(EquipementType type, int id, string nom)>();

            // N'ajouter que les équipements IsTracked=true
            var olts = await _db.Olts.Where(o => o.ZoneId == zoneId && o.IsTracked).ToListAsync();
            attendus.AddRange(olts.Select(o => (EquipementType.OLT, o.Id, o.Nom)));

            var fdts = await _db.Fdts
                .Include(f => f.Olt)
                .Where(f => f.Olt.ZoneId == zoneId && f.IsTracked).ToListAsync();
            attendus.AddRange(fdts.Select(f => (EquipementType.FDT, f.Id, f.Nom)));

            var fats = await _db.Fats
                .Include(f => f.Fdt).ThenInclude(f => f.Olt)
                .Where(f => f.Fdt.Olt.ZoneId == zoneId && f.IsTracked).ToListAsync();
            attendus.AddRange(fats.Select(f => (EquipementType.FAT, f.Id, f.Nom)));

            var bpis = await _db.Bpis
                .Include(b => b.Fdt).ThenInclude(f => f.Olt)
                .Where(b => b.Fdt.Olt.ZoneId == zoneId && b.IsTracked).ToListAsync();
            attendus.AddRange(bpis.Select(b => (EquipementType.BPI, b.Id, b.Nom)));

            var boitiers = await _db.BoitiersEtage
                .Include(be => be.Bpi).ThenInclude(b => b.Fdt).ThenInclude(f => f.Olt)
                .Where(be => be.Bpi.Fdt.Olt.ZoneId == zoneId && be.IsTracked).ToListAsync();
            attendus.AddRange(boitiers.Select(be => (EquipementType.BoitierEtage, be.Id, be.Nom)));

            var fibres = await _db.Fibres
                .Where(f => f.ZoneId == zoneId && f.IsTracked)
                .ToListAsync();
            attendus.AddRange(fibres.Select(f => (EquipementType.Fibre, f.Id, f.Nom)));

            // Supprimer orphelins
            var orphelins = existantes.Where(e =>
                !attendus.Any(a => a.type == e.EquipementType && a.id == e.EquipementId)).ToList();
            if (orphelins.Count > 0)
                _db.TodoListesZones.RemoveRange(orphelins);

            // Ajouter manquants
            var existantesKeys = existantes
                .Select(e => (e.EquipementType, e.EquipementId)).ToHashSet();

            foreach (var (type, id, nom) in attendus)
            {
                if (!existantesKeys.Contains((type, id)))
                {
                    // OLT → Terminé par défaut; autres → NonFait
                    var statut = type == EquipementType.OLT ? TacheStatut.Termine : TacheStatut.NonFait;
                    _db.TodoListesZones.Add(new TodoListeZone
                    {
                        ZoneId = zoneId,
                        EquipementType = type,
                        EquipementId = id,
                        EquipementNom = nom,
                        Statut = statut,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
            }

            await _db.SaveChangesAsync();
            // fromEquipmentChange=true : changement venant d'un ajout/suppression d'équipement
            if (triggerRecalc)
                await RecalcZoneProgression(zoneId, fromEquipmentChange: true);
        }

        // ── SyncTodoProjet ───────────────────────────────────
        public async Task SyncTodoProjet(int projetId)
        {
            if (projetId <= 0) return;

            var zones = await _db.Zones.Where(z => z.ProjetId == projetId).ToListAsync();
            var existantes = await _db.TodoListesProjets
                .Where(t => t.ProjetId == projetId).ToListAsync();

            // Supprimer orphelins
            var orphelins = existantes.Where(e => !zones.Any(z => z.Id == e.ZoneId)).ToList();
            if (orphelins.Count > 0)
                _db.TodoListesProjets.RemoveRange(orphelins);

            // Ajouter manquants
            var existantesZoneIds = existantes.Select(e => e.ZoneId).ToHashSet();
            foreach (var zone in zones)
            {
                if (!existantesZoneIds.Contains(zone.Id))
                {
                    _db.TodoListesProjets.Add(new TodoListeProjet
                    {
                        ProjetId = projetId,
                        ZoneId = zone.Id,
                        Statut = TacheStatut.NonFait,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
            }

            await _db.SaveChangesAsync();
            await RecalcProjetProgression(projetId, fromEquipmentChange: false);
        }
    }
}
