// ============================================================
// SmartGPON — Infrastructure/Data/DataSeeder.cs
// Génération de Mock Data massive pour tests intégraux
// ============================================================
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using SmartGPON.Core.Entities;
using SmartGPON.Core.Enums;

namespace SmartGPON.Infrastructure.Data
{
    public static class DataSeeder
    {
        public static async Task SeedTestDataAsync(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            ILogger logger)
        {
            logger.LogInformation("Début de la génération de fausses données (Mock Data)…");

            // ── 1. UTILISATEURS DE TEST ─────────────────────────────
            async Task<ApplicationUser?> EnsureUser(string email, string pw, string fName, string lName, string role, PosteType pType)
            {
                var u = await userManager.FindByEmailAsync(email);
                if (u != null) return u;
                
                u = new ApplicationUser
                {
                    UserName = email, Email = email, EmailConfirmed = true,
                    FirstName = fName, LastName = lName, PosteType = pType,
                    SecurityStamp = Guid.NewGuid().ToString()
                };
                var r = await userManager.CreateAsync(u, pw);
                if (r.Succeeded) await userManager.AddToRoleAsync(u, role);
                return r.Succeeded ? u : null;
            }

            var chef      = await EnsureUser("chef@smartgpon.local",     "Chef@123456",   "Karim",   "Benali",   UserRoles.Membre, PosteType.ChefProjet);
            var chef2     = await EnsureUser("chef2@smartgpon.local",    "Chef@123456",   "Salim",   "Madi",     UserRoles.Membre, PosteType.ChefProjet);
            var terrain   = await EnsureUser("terrain@smartgpon.local",  "Tech@123456",   "Mehdi",   "Ziani",    UserRoles.Membre, PosteType.TechTerrain);
            var dessin    = await EnsureUser("dessin@smartgpon.local",   "Dessin@123456", "Amina",   "Chaoui",   UserRoles.Membre, PosteType.TechDessin);
            var visiteur  = await EnsureUser("visiteur@smartgpon.local", "Visit@123456",  "Rachid",  "Messaoud", UserRoles.Visiteur, PosteType.Lecteur);

            // ── 2. CLIENTS ───────────────────────────────────────────
            var cAT  = new Client { Nom = "Algérie Télécom", Code = "AT", Representateur = "M. Djamel" };
            var cMOB = new Client { Nom = "Mobilis", Code = "MOB", Representateur = "Mme Nadia" };
            var cOOR = new Client { Nom = "Ooredoo", Code = "OOR", Representateur = "M. Nassim" };
            db.Clients.AddRange(cAT, cMOB, cOOR);
            await db.SaveChangesAsync();

            // ── 3. PROJETS ───────────────────────────────────────────
            var now = DateTime.Now;
            var p1 = new Projet { ClientId = cAT.Id, Nom = "Déploiement FTTH Alger Centre", Statut = ProjetStatut.EnCours, DateDebut = now.AddDays(-30), DateFin = now.AddDays(60) };
            var p2 = new Projet { ClientId = cAT.Id, Nom = "Extension Réseau Bab El Oued", Statut = ProjetStatut.EnCours, DateDebut = now, DateFin = now.AddDays(90) };
            var p3 = new Projet { ClientId = cMOB.Id, Nom = "Couverture Oran Est", Statut = ProjetStatut.Suspendu, DateDebut = now.AddDays(-60), DateFin = now.AddDays(30) };
            var p4 = new Projet { ClientId = cOOR.Id, Nom = "Pilote GPON Constantine", Statut = ProjetStatut.Termine, DateDebut = now.AddDays(-120), DateFin = now.AddDays(-10) };
            db.Projets.AddRange(p1, p2, p3, p4);
            await db.SaveChangesAsync();

            // ── 4. ZONES & CHAMBRES ──────────────────────────────────
            var z1 = new Zone { ProjetId = p1.Id, Nom = "Secteur Audin", Latitude = 36.7725m, Longitude = 3.0560m, DateDebut = now.AddDays(-20), DateFin = now.AddDays(20) };
            var z2 = new Zone { ProjetId = p1.Id, Nom = "Secteur Telemly", Latitude = 36.7690m, Longitude = 3.0510m, DateDebut = now.AddDays(21), DateFin = now.AddDays(50) };
            var z3 = new Zone { ProjetId = p2.Id, Nom = "Secteur BEO Nord", Latitude = 36.7880m, Longitude = 3.0450m, DateDebut = now.AddDays(10), DateFin = now.AddDays(80) };
            var z4 = new Zone { ProjetId = p3.Id, Nom = "Secteur Bir El Djir", Latitude = 35.7350m, Longitude = -0.6120m, DateDebut = now.AddDays(-50), DateFin = now.AddDays(20) };
            db.Zones.AddRange(z1, z2, z3, z4);
            await db.SaveChangesAsync();

            // Chambres
            db.Chambres.AddRange(
                new Chambre { ZoneId = z1.Id, Latitude = 36.7728m, Longitude = 3.0565m },
                new Chambre { ZoneId = z1.Id, Latitude = 36.7731m, Longitude = 3.0570m },
                new Chambre { ZoneId = z2.Id, Latitude = 36.7695m, Longitude = 3.0515m }
            );

            // ── 5. EQUIPEMENTS (OLT -> FDT -> FAT -> BPI -> BOITIER) ─
            // Z1 : 1 OLT, 2 FDT.
            var olt1 = new Olt { ZoneId = z1.Id, Nom = "OLT-AUDIN-1", IpAddress = "10.0.1.10", NbrePorts = 8, IsTracked = true };
            db.Olts.Add(olt1); await db.SaveChangesAsync();

            var fdt1 = new Fdt { OltId = olt1.Id, Nom = "FDT-001", Latitude = 36.7726m, Longitude = 3.0562m, IsTracked = true };
            var fdt2 = new Fdt { OltId = olt1.Id, Nom = "FDT-002", Latitude = 36.7730m, Longitude = 3.0570m, IsTracked = true };
            db.Fdts.AddRange(fdt1, fdt2); await db.SaveChangesAsync();

            // Z2 : 1 OLT préexistant (pas tracké)
            var olt2 = new Olt { ZoneId = z2.Id, Nom = "OLT-TLM-EXISTING", IpAddress = "10.0.2.1", NbrePorts = 16, IsTracked = false };
            db.Olts.Add(olt2); await db.SaveChangesAsync();
            var fdt3 = new Fdt { OltId = olt2.Id, Nom = "FDT-003", Latitude = 36.7691m, Longitude = 3.0512m, IsTracked = true };
            db.Fdts.Add(fdt3); await db.SaveChangesAsync();

            // Z4 : 1 OLT (Suspendu)
            var olt3 = new Olt { ZoneId = z4.Id, Nom = "OLT-ORAN-1", IpAddress = "10.10.1.5", NbrePorts = 16, IsTracked = true };
            db.Olts.Add(olt3); await db.SaveChangesAsync();

            // Splitters pour FDT1
            db.Splitters.AddRange(
                new Splitter { FdtId = fdt1.Id, TypeSplitter = TypeSplitter.x8, Quantite = 2, IsActive = true },
                new Splitter { FdtId = fdt1.Id, TypeSplitter = TypeSplitter.x64, Quantite = 1, IsActive = true }
            );
            await db.SaveChangesAsync();

            // FATs (Souterrain / Raccordement Clientèle)
            var fat1 = new Fat { FdtId = fdt1.Id, Nom = "FAT-001", Capacite = 8, Latitude = 36.7727m, Longitude = 3.0563m, IsTracked = true };
            var fat2 = new Fat { FdtId = fdt2.Id, Nom = "FAT-002", Capacite = 16, Latitude = 36.7732m, Longitude = 3.0571m, IsTracked = true };
            db.Fats.AddRange(fat1, fat2); await db.SaveChangesAsync();

            // BPIs (Immeubles) => BoitiersEtage
            var bpi1 = new Bpi { FdtId = fdt1.Id, Nom = "BPI-Batiment-A", Capacite = 16, Latitude = 36.7728m, Longitude = 3.0566m, IsTracked = true };
            var bpi2 = new Bpi { FdtId = fdt3.Id, Nom = "BPI-Batiment-B", Capacite = 8, Latitude = 36.7692m, Longitude = 3.0514m, IsTracked = true };
            db.Bpis.AddRange(bpi1, bpi2); await db.SaveChangesAsync();

            // Boitiers d'étage (Ajout specifique demandé au plan)
            db.BoitiersEtage.AddRange(
                new BoitierEtage { BpiId = bpi1.Id, Nom = "BE-BatA-RDC", Etage = 0, Capacite = 4, Latitude=36.7728m, Longitude=3.0566m, IsTracked=true },
                new BoitierEtage { BpiId = bpi1.Id, Nom = "BE-BatA-E1", Etage = 1, Capacite = 4, Latitude=36.7728m, Longitude=3.0566m, IsTracked=true },
                new BoitierEtage { BpiId = bpi1.Id, Nom = "BE-BatA-E2", Etage = 2, Capacite = 4, Latitude=36.7728m, Longitude=3.0566m, IsTracked=true }
            );
            await db.SaveChangesAsync();

            // ── 6. FIBRES OPTIQUES ───────────────────────────────────
            // Quelques fibres pour tester les tableaux de fibres
            db.Fibres.AddRange(
                new Fibre { ZoneId = z1.Id, Nom = "F-TR-001", TypeFibre = TypeFibre.FO_144, Indice = 1, Longueur = 1500, IsTracked = true },
                new Fibre { ZoneId = z1.Id, Nom = "F-DS-001", TypeFibre = TypeFibre.FO_48, Indice = 1, Longueur = 400, IsTracked = true },
                new Fibre { ZoneId = z1.Id, Nom = "F-DS-002", TypeFibre = TypeFibre.FO_24, Indice = 2, Longueur = 600, IsTracked = true },
                new Fibre { ZoneId = z2.Id, Nom = "F-TR-002", TypeFibre = TypeFibre.FO_144, Indice = 1, Longueur = 2200, IsTracked = true },
                new Fibre { ZoneId = z2.Id, Nom = "F-BR-001", TypeFibre = TypeFibre.FO_4, Indice = 1, Longueur = 50, IsTracked = true }
            );

            // ── 7. AFFECTATIONS (USER PROJECT ASSIGNMENTS) ───────────
            if (chef != null)
            {
                db.UserProjectAssignments.Add(new UserProjectAssignment { UserId = chef.Id, ProjetId = p1.Id });
                db.UserProjectAssignments.Add(new UserProjectAssignment { UserId = chef.Id, ProjetId = p2.Id });
            }
            if (chef2 != null)
            {
                db.UserProjectAssignments.Add(new UserProjectAssignment { UserId = chef2.Id, ProjetId = p3.Id });
            }
            if (terrain != null)
            {
                db.UserProjectAssignments.Add(new UserProjectAssignment { UserId = terrain.Id, ProjetId = p1.Id });
                db.UserProjectAssignments.Add(new UserProjectAssignment { UserId = terrain.Id, ProjetId = p2.Id, ZoneId = z3.Id });
            }
            if (dessin != null)
            {
                db.UserProjectAssignments.Add(new UserProjectAssignment { UserId = dessin.Id, ProjetId = p1.Id });
                db.UserProjectAssignments.Add(new UserProjectAssignment { UserId = dessin.Id, ProjetId = p3.Id });
            }
            await db.SaveChangesAsync();

            // (Note: Les objets métiers comme TodoLists, Validations, AuditLogs et Alerts de sécurité 
            // ne sont pas générés automatiquement ici. Le Superviseur/Chef de projet ou les techniciens 
            // devront cliquer dans l'application pour déclencher les vrais mécanismes internes SmartGPON.)

            logger.LogInformation("DataSeed: Injecté 3 Clients, 4 Projets, 4 Zones, 3 OLTs, 3 FDTs, 2 FATs, 2 BPIs, 3 BE. (Zéro données forcées)");
        }
    }
}
