// ============================================================
// SmartGPON — Services/PlanningZoneService.cs
// ============================================================
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Entities;
using SmartGPON.Core.Enums;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Core.Interfaces;

namespace SmartGPON.Web.Services
{
    // ── DTOs internes ────────────────────────────────────────
    public class GanttBlocDto
    {
        public string Entite { get; set; } = string.Empty;   // "OLT","Fibre","FDT","FAT","BPI","BoitierEtage"
        public int Ordre { get; set; }
        public int DebutJour { get; set; }   // offset depuis zone.DateDebut (jours)
        public int DureeJours { get; set; }
    }

    public class GaussDto
    {
        public double Mu { get; set; }
        public double Sigma { get; set; }
        public double ProbFinDansLesTemps { get; set; }
        public List<double[]> Points { get; set; } = new(); // [x, y]
    }

    public class PerteDto
    {
        public double ProbabiliteRetard { get; set; }
        public double DepassementProbable { get; set; }
        public double DepassementCritique { get; set; }
        public List<double[]> Points { get; set; } = new(); // [x, y]
    }

    public class MarkovEtat { public string Nom { get; set; } = ""; public string Couleur { get; set; } = ""; }
    public class MarkovPredict { public string Etat { get; set; } = ""; public double Prob { get; set; } }
    public class MarkovDto
    {
        public string EtatActuel { get; set; } = "NonCommencé";
        public double[][] Matrice { get; set; } = [];
        public List<MarkovEtat> Etats { get; set; } = new();
        public MarkovPredict PredT7 { get; set; } = new();
        public MarkovPredict PredT30 { get; set; } = new();
        public MarkovPredict PredFin { get; set; } = new();
    }

    public class EntiteDto
    {
        public string Type { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Ordre { get; set; }
    }

    public class TodoTacheDto
    {
        public int Id { get; set; }
        public string EquipementNom { get; set; } = string.Empty;
        public string EquipementType { get; set; } = string.Empty;
        public string Statut { get; set; } = string.Empty;
    }

    public class PlanningCoreDtoResult
    {
        public int PlanningId { get; set; }
        public Guid VersionToken { get; set; }
        public List<GanttBlocDto> GanttBlocs { get; set; } = new();
        public string Description { get; set; } = string.Empty;
        public DateTime DateDebut { get; set; }
        public DateTime DateFin { get; set; }
        public List<EntiteDto> Entites { get; set; } = new();
        public List<TodoTacheDto> Taches { get; set; } = new();
        public DateTime? LastIaCallAt { get; set; }
    }

    public class PlanningAnalyticsDtoResult
    {
        public GaussDto? Gauss { get; set; }
        public PerteDto? Perte { get; set; }
        public MarkovDto? Markov { get; set; }
        public IaAnalyseResult? Ia { get; set; }
    }

    // ── Service ──────────────────────────────────────────────
    public class PlanningZoneService
    {
        private readonly ApplicationDbContext _db;
        private readonly GeminiService _gemini;
        private readonly IProgressionService _prog;

        // Ordre logique FTTH
        private static readonly List<string> OrdreEntites = new()
            { "OLT", "Fibre", "FDT", "FAT", "BPI", "BoitierEtage" };

        private static readonly Dictionary<string, int> OrdreMap =
            OrdreEntites.Select((e, i) => (e, i)).ToDictionary(x => x.e, x => x.i);

        public PlanningZoneService(ApplicationDbContext db, GeminiService gemini, IProgressionService prog)
        {
            _db = db;
            _gemini = gemini;
            _prog = prog;
        }

        // Exposé au controller sans jamais transmettre la clé au client (Fix #4)
        public bool GeminiConfigured => _gemini.IsConfigured;

        // ── GetOrCreate ──────────────────────────────────────
        public async Task<PlanningZone> GetOrCreateAsync(int projetId, int zoneId)
        {
            var p = await _db.PlanningZones
                .FirstOrDefaultAsync(x => x.ProjetId == projetId && x.ZoneId == zoneId);
            if (p != null) return p;

            p = new PlanningZone
            {
                ProjetId = projetId,
                ZoneId = zoneId,
                VersionToken = Guid.NewGuid()
            };
            _db.PlanningZones.Add(p);
            await _db.SaveChangesAsync();
            return p;
        }

        // ── BuildCore ────────────────────────────────────────
        public async Task<PlanningCoreDtoResult?> BuildCoreAsync(int projetId, int zoneId)
        {
            var projet = await _db.Projets.FindAsync(projetId);
            var zone = await _db.Zones
                .Include(z => z.Olts)
                .Include(z => z.Fibres)
                .Include(z => z.TodoListeZones)
                .FirstOrDefaultAsync(z => z.Id == zoneId && z.ProjetId == projetId);

            if (projet == null || zone == null) return null;

            // Validation dates Zone (pas Projet) — Fix échelle temporelle
            if (zone.DateDebut == null || zone.DateFin == null || zone.DateFin <= zone.DateDebut)
                return null; // le controller retourne BadRequest sur null

            // Initialisation/Synchronisation forcée des tâches
            // Enveloppé en try/catch pour ne pas bloquer l'affichage si la sync échoue
            try { await _prog.SyncTodoZone(zoneId, triggerRecalc: false); }
            catch (Exception ex) { Console.WriteLine($"[Planning] SyncTodoZone failed (non-fatal): {ex.Message}"); }

            var planning = await GetOrCreateAsync(projetId, zoneId);

            // Entités présentes dans la zone
            var entites = BuildEntiteList(projetId, zoneId);

            // Re-query les tâches après le sync pour avoir les données fraîches
            var taches = await _db.TodoListesZones
                .Where(t => t.ZoneId == zoneId)
                .Select(t => new TodoTacheDto
                {
                    Id = t.Id,
                    EquipementNom = t.EquipementNom,
                    EquipementType = t.EquipementType.ToString(),
                    Statut = t.Statut.ToString()
                })
                .ToListAsync();

            // Gantt
            var ganttBlocs = planning.GanttJson != null
                ? JsonSerializer.Deserialize<List<GanttBlocDto>>(planning.GanttJson) ?? new()
                : new List<GanttBlocDto>();

            return new PlanningCoreDtoResult
            {
                PlanningId = planning.Id,
                VersionToken = planning.VersionToken,
                GanttBlocs = ganttBlocs,
                Description = planning.Description ?? string.Empty,
                DateDebut = zone.DateDebut!.Value,    // dates de la Zone
                DateFin = zone.DateFin!.Value,
                Entites = entites,
                Taches = taches,
                LastIaCallAt = planning.LastIaCallAt
            };
        }

        // ── BuildAnalytics ───────────────────────────────────
        public async Task<PlanningAnalyticsDtoResult> BuildAnalyticsAsync(int planningId)
        {
            var p = await _db.PlanningZones.FindAsync(planningId);
            if (p == null) return new();

            return new PlanningAnalyticsDtoResult
            {
                Gauss = p.GaussJson != null
                    ? JsonSerializer.Deserialize<GaussDto>(p.GaussJson) : null,
                Perte = p.PerteJson != null
                    ? JsonSerializer.Deserialize<PerteDto>(p.PerteJson) : null,
                Markov = p.MarkovJson != null
                    ? JsonSerializer.Deserialize<MarkovDto>(p.MarkovJson) : null,
                Ia = p.IaAnalyseJson != null
                    ? JsonSerializer.Deserialize<IaAnalyseResult>(p.IaAnalyseJson) : null
            };
        }

        // ── SaveGantt (Fix #4 VersionToken) ─────────────────
        public async Task<(bool ok, bool conflict, Guid newToken)> SaveGanttAsync(
            int planningId, string ganttJson, Guid clientToken)
        {
            var p = await _db.PlanningZones.FindAsync(planningId);
            if (p == null) return (false, false, Guid.Empty);
            if (p.VersionToken != clientToken) return (false, true, p.VersionToken);

            p.GanttJson = ganttJson;
            p.VersionToken = Guid.NewGuid();
            p.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return (true, false, p.VersionToken);
        }

        // ── SaveDescription (Fix #9 — géré côté controller/401) ─
        public async Task<bool> SaveDescriptionAsync(int planningId, string description)
        {
            var p = await _db.PlanningZones.FindAsync(planningId);
            if (p == null) return false;
            p.Description = description;
            p.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return true;
        }

        // ── CallIa + Compute ─────────────────────────────────
        public async Task<(bool ok, string? error, PlanningAnalyticsDtoResult? result)> CallIaAndComputeAsync(
            int planningId,
            List<GanttBlocDto> ganttBlocsFromClient,
            string description)
        {
            var p = await _db.PlanningZones
                .Include(x => x.Projet)
                .Include(x => x.Zone).ThenInclude(z => z.TodoListeZones)
                .FirstOrDefaultAsync(x => x.Id == planningId);
            if (p == null) return (false, "Not found", null);

            // Fix #2 — Cooldown 5 min
            if (p.LastIaCallAt.HasValue &&
                DateTime.UtcNow - p.LastIaCallAt.Value < TimeSpan.FromMinutes(5))
            {
                var restant = 5 - (DateTime.UtcNow - p.LastIaCallAt.Value).TotalMinutes;
                return (false, $"cooldown:{Math.Ceiling(restant)}", null);
            }

            var entites = BuildEntiteList(p.ProjetId, p.ZoneId).Select(e => e.Type).ToList();
            // Durée basée sur les dates de la ZONE (pas du Projet)
            var nbJours = p.Zone.DateDebut.HasValue && p.Zone.DateFin.HasValue
                ? (int)(p.Zone.DateFin.Value - p.Zone.DateDebut.Value).TotalDays
                : 90;
            var taches = p.Zone.TodoListeZones
                .Select(t => $"{t.EquipementNom}:{t.Statut}").ToList();
            var ganttJson = JsonSerializer.Serialize(ganttBlocsFromClient);

            IaAnalyseResult? ia = null;
            if (_gemini.IsConfigured)
            {
                ia = await _gemini.AnalyserAsync(p.Zone.Nom, entites, nbJours, taches, description, ganttJson);
            }

            // Calculs
            var gauss = ComputeGauss(ganttBlocsFromClient, p.Zone.TodoListeZones.ToList(), ia, nbJours);
            var perte = ComputePerte(gauss, ia);
            var markov = ComputeMarkov(p.Zone.TodoListeZones.ToList(), ia);

            // Fix #6 — Valider GanttAjuste avant de persister
            if (ia?.GanttAjuste != null)
            {
                var entitesConnues = new HashSet<string>(OrdreEntites, StringComparer.OrdinalIgnoreCase);
                ia.GanttAjuste = ia.GanttAjuste
                    .Where(b => entitesConnues.Contains(b.Entite)
                             && b.DebutJour >= 0
                             && b.DureeJours >= 1)
                    .ToList();
            }

            // Persister
            p.GaussJson = JsonSerializer.Serialize(gauss);
            p.PerteJson = JsonSerializer.Serialize(perte);
            p.MarkovJson = JsonSerializer.Serialize(markov);
            p.IaAnalyseJson = ia != null ? JsonSerializer.Serialize(ia) : null;
            p.LastIaCallAt = DateTime.UtcNow;
            p.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            return (true, null, new PlanningAnalyticsDtoResult
            {
                Gauss = gauss,
                Perte = perte,
                Markov = markov,
                Ia = ia
            });
        }

        // ── Calcul Gauss ─────────────────────────────────────
        private static GaussDto ComputeGauss(
            List<GanttBlocDto> blocs,
            List<TodoListeZone> taches,
            IaAnalyseResult? ia,
            int nbJoursTotal)
        {
            // μ = moyenne des durées des blocs (ou nbJoursTotal si aucun bloc)
            double mu = blocs.Count > 0
                ? blocs.Average(b => (double)b.DureeJours)
                : nbJoursTotal / Math.Max(OrdreEntites.Count, 1.0);

            // σ de base : 15% de μ, ajusté par risqueScore IA
            double risqueFactor = ia != null ? ia.RisqueScore / 10.0 : 0.3;
            double sigma = Math.Max(1, mu * (0.10 + risqueFactor * 0.20));

            // Variance tâches non faites
            int nonFaites = taches.Count(t => t.Statut == TacheStatut.NonFait);
            if (taches.Count > 0)
                sigma *= (1 + 0.1 * nonFaites / taches.Count);

            // Probabilité de finir avant nbJoursTotal
            double z = (nbJoursTotal - mu) / Math.Max(sigma, 0.001);
            double prob = NormalCdf(z);

            // 100 points courbe gaussienne de [μ-3σ, μ+3σ]
            var points = new List<double[]>();
            double xMin = mu - 3 * sigma;
            double xMax = mu + 3 * sigma;
            for (int i = 0; i <= 100; i++)
            {
                double x = xMin + i * (xMax - xMin) / 100;
                double y = (1 / (sigma * Math.Sqrt(2 * Math.PI)))
                           * Math.Exp(-0.5 * Math.Pow((x - mu) / sigma, 2));
                points.Add([Math.Round(x, 2), Math.Round(y, 6)]);
            }

            return new GaussDto
            {
                Mu = Math.Round(mu, 1),
                Sigma = Math.Round(sigma, 1),
                ProbFinDansLesTemps = Math.Round(prob * 100, 1),
                Points = points
            };
        }

        // ── Calcul Perte ──────────────────────────────────────
        private static PerteDto ComputePerte(GaussDto gauss, IaAnalyseResult? ia)
        {
            double probBase = ia?.ProbabiliteRetard ?? (1 - gauss.ProbFinDansLesTemps / 100);
            double depassProb = Math.Round(gauss.Sigma * (1 + (ia?.RisqueScore ?? 3) / 10.0), 1);
            double depassCritique = Math.Round(gauss.Sigma * 2.5, 1);

            // 61 points : x = 0..60 jours de dépassement
            var points = new List<double[]>();
            for (int i = 0; i <= 60; i++)
            {
                double z = (i - depassProb) / Math.Max(gauss.Sigma, 0.001);
                double cumul = 1 - NormalCdf(z);
                points.Add([i, Math.Round(Math.Min(cumul, 1) * 100, 2)]);
            }

            return new PerteDto
            {
                ProbabiliteRetard = Math.Round(probBase * 100, 1),
                DepassementProbable = depassProb,
                DepassementCritique = depassCritique,
                Points = points
            };
        }

        // ── Calcul Markov ────────────────────────────────────
        private static MarkovDto ComputeMarkov(List<TodoListeZone> taches, IaAnalyseResult? ia)
        {
            int total = taches.Count;
            int termines = taches.Count(t => t.Statut == TacheStatut.Termine);
            int enCours  = taches.Count(t => t.Statut == TacheStatut.EnCours);

            double pRisque = ia != null ? Math.Min(ia.RisqueScore / 10.0 * 0.3, 0.3) : 0.15;
            double pTermine = total > 0 ? (double)termines / total * 0.2 : 0.05;

            // Matrice 5x5 : NCom, EnCours, AtRisque, Bloqué, Terminé
            var m = new double[5][];
            m[0] = [0, 1 - pRisque, pRisque, 0, 0];                              // NonCommencé
            m[1] = [0, 0.7 - pRisque, 0.15 + pRisque, 0.05, pTermine];           // EnCours
            m[2] = [0, 0.35, 0.35 - pRisque, 0.2 + pRisque, pTermine * 0.5];     // AtRisque
            m[3] = [0, 0.25, 0.30, 0.40, pTermine * 0.25];                       // Bloqué
            m[4] = [0, 0, 0, 0, 1];                                               // Terminé

            // Normaliser chaque ligne
            for (int i = 0; i < 5; i++)
            {
                double s = m[i].Sum();
                for (int j = 0; j < 5; j++) m[i][j] = Math.Round(m[i][j] / s * 100, 1);
            }

            // État actuel
            string etat = termines == total && total > 0 ? "Terminé"
                : enCours > 0 ? "EnCours"
                : ia?.RisqueScore >= 7 ? "AtRisque"
                : "NonCommencé";

            var etats = new List<MarkovEtat>
            {
                new() { Nom = "NonCommencé", Couleur = "#6c757d" },
                new() { Nom = "EnCours",     Couleur = "#0d6efd" },
                new() { Nom = "AtRisque",    Couleur = "#fd7e14" },
                new() { Nom = "Bloqué",      Couleur = "#dc3545" },
                new() { Nom = "Terminé",     Couleur = "#198754" }
            };

            int stateIdx = etats.FindIndex(e => e.Nom == etat);
            var stateVec7  = MultiplyMatpow(m, stateIdx, 7);
            var stateVec30 = MultiplyMatpow(m, stateIdx, 30);
            var stateVecFin= MultiplyMatpow(m, stateIdx, 90);

            return new MarkovDto
            {
                EtatActuel = etat,
                Matrice = m,
                Etats = etats,
                PredT7  = MaxEtat(stateVec7, etats),
                PredT30 = MaxEtat(stateVec30, etats),
                PredFin = MaxEtat(stateVecFin, etats)
            };
        }

        // ── Helpers Markov ───────────────────────────────────
        private static double[] MultiplyMatpow(double[][] m, int startState, int steps)
        {
            double[] v = new double[5];
            v[startState] = 1.0;
            for (int s = 0; s < Math.Min(steps, 50); s++)
            {
                double[] next = new double[5];
                for (int i = 0; i < 5; i++)
                    for (int j = 0; j < 5; j++)
                        next[j] += v[i] * m[i][j] / 100.0;
                v = next;
            }
            return v;
        }

        private static MarkovPredict MaxEtat(double[] vec, List<MarkovEtat> etats)
        {
            int idx = Array.IndexOf(vec, vec.Max());
            return new MarkovPredict
            {
                Etat = etats[idx].Nom,
                Prob = Math.Round(vec[idx] * 100, 1)
            };
        }

        // ── Normal CDF (approx) ──────────────────────────────
        private static double NormalCdf(double z)
        {
            double t = 1 / (1 + 0.2316419 * Math.Abs(z));
            double poly = t * (0.319381530 + t * (-0.356563782
                            + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
            double pdf = Math.Exp(-0.5 * z * z) / Math.Sqrt(2 * Math.PI);
            double cdf = 1 - pdf * poly;
            return z >= 0 ? cdf : 1 - cdf;
        }

        // ── Entités présentes dans la zone ───────────────────
        private List<EntiteDto> BuildEntiteList(int projetId, int zoneId)
        {
            // On construit la liste de façon synchrone à partir des données déjà incluses
            // (Note: dans le contrôleur on fera un Include complet)
            var list = new List<EntiteDto>();

            // On utilise une Query rapide pour chaque type
            var hasOlt   = _db.Olts.Any(o => o.ZoneId == zoneId);
            var hasFibre = _db.Fibres.Any(f => f.ZoneId == zoneId);
            var hasFdt   = _db.Fdts.Any(f => f.Olt.ZoneId == zoneId);
            var hasFat   = _db.Fats.Any(f => f.Fdt.Olt.ZoneId == zoneId);
            var hasBpi   = _db.Bpis.Any(b => b.Fdt.Olt.ZoneId == zoneId);
            var hasBe    = _db.BoitiersEtage.Any(b => b.Bpi.Fdt.Olt.ZoneId == zoneId);

            if (hasOlt)   list.Add(new EntiteDto { Type = "OLT",          Ordre = 0, Count = _db.Olts.Count(o => o.ZoneId == zoneId) });
            if (hasFibre) list.Add(new EntiteDto { Type = "Fibre",        Ordre = 1, Count = _db.Fibres.Count(f => f.ZoneId == zoneId) });
            if (hasFdt)   list.Add(new EntiteDto { Type = "FDT",          Ordre = 2, Count = _db.Fdts.Count(f => f.Olt.ZoneId == zoneId) });
            if (hasFat)   list.Add(new EntiteDto { Type = "FAT",          Ordre = 3, Count = _db.Fats.Count(f => f.Fdt.Olt.ZoneId == zoneId) });
            if (hasBpi)   list.Add(new EntiteDto { Type = "BPI",          Ordre = 4, Count = _db.Bpis.Count(b => b.Fdt.Olt.ZoneId == zoneId) });
            if (hasBe)    list.Add(new EntiteDto { Type = "BoitierEtage", Ordre = 5, Count = _db.BoitiersEtage.Count(b => b.Bpi.Fdt.Olt.ZoneId == zoneId) });

            return list;
        }
    }
}
