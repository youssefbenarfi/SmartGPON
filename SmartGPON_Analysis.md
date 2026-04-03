# Analyse Complète de SmartGPON

## Contexte

SmartGPON est une **application web ASP.NET Core 8.0 MVC** de gestion d'infrastructure réseau
GPON (Gigabit Passive Optical Network) / FTTH, conçue pour des opérateurs télécoms algériens.
Elle permet de planifier, déployer et superviser des projets de fibre optique avec contrôle
d'accès, audit, workflows d'approbation, module planning Gantt avec analyse IA (Google Gemini)
et monitoring de sécurité.

---

## 1. Stack Technique

| Couche | Technologie |
|--------|-------------|
| **Backend** | ASP.NET Core 8.0 (MVC + Razor Views) |
| **ORM** | Entity Framework Core 8.0 |
| **Base de données** | SQL Server (connexion locale Windows Auth, `MultipleActiveResultSets=false`) |
| **Authentification** | ASP.NET Identity (cookies, 8h sliding) |
| **Frontend** | Bootstrap 5.3.3 + Bootstrap Icons 1.11.3 + Vanilla JS ES6+ |
| **Charts** | Chart.js 4.4.4 + date-fns adapter |
| **IA externe** | Google Gemini 2.0 Flash API (analyse planification) |
| **Hébergement** | Kestrel (http://localhost:5000) + mode Kiosk Edge |
| **Langue** | Français uniquement (pas d'i18n) |

**Dépendances NuGet :**
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 8.0.0
- `Microsoft.EntityFrameworkCore.SqlServer` 8.0.0
- `Microsoft.EntityFrameworkCore.Tools` 8.0.0
- `Microsoft.Extensions.Caching.Memory` 8.0.1

**Note :** `MultipleActiveResultSets=false` — volontairement désactivé pour compatibilité avec
les transactions EF Core (évite les conflits de result sets multiples sur une même connexion).

---

## 2. Architecture & Structure du Projet

```
SmartGPON/
├── Program.cs                          # Point d'entrée, DI, middleware, seed, schéma Fibres
├── Controllers/                        # 23 contrôleurs MVC
│   ├── RbacControllerBase.cs           # Classe de base (audit, permissions, fichiers)
│   ├── AccountController.cs            # Login/Logout
│   ├── HomeController.cs               # Dashboard + Architecture GPON
│   ├── ClientsController.cs            # CRUD Clients
│   ├── ProjetsController.cs            # CRUD Projets + upload fichiers
│   ├── ZonesController.cs              # CRUD Zones + upload fichiers
│   ├── OltsController.cs               # CRUD OLTs
│   ├── FdtsController.cs               # CRUD FDTs
│   ├── FatsController.cs               # CRUD FATs
│   ├── BpisController.cs               # CRUD BPIs + Détails
│   ├── BoitiersEtageController.cs      # CRUD Boîtiers d'étage
│   ├── FibresController.cs             # CRUD Fibres optiques — modèle stock zone (Phase A)
│   ├── SecurityController.cs           # Sécurité (simulations, alertes, OLTs malveillants)
│   ├── UsersController.cs              # Gestion utilisateurs (Superviseur uniquement)
│   ├── ResourcesController.cs          # Upload/download/suppression fichiers
│   ├── AssignmentsController.cs        # Affectations utilisateurs/projets
│   ├── TodoController.cs               # Listes de tâches progression
│   ├── PlanningController.cs           # Gantt + analytics + analyse IA Gemini
│   ├── ApprovalsController.cs          # Workflow approbations
│   ├── AuditLogsController.cs          # Journal d'audit (filtres avancés)
│   ├── NotificationsController.cs      # Notifications temps réel
│   ├── DevResetController.cs           # Utilitaires développement (masqué prod)
│   └── ShutdownController.cs           # Arrêt mode kiosk
├── Core/
│   ├── Entities/GponEntities.cs        # 22+ entités EF Core
│   ├── Enums/Enums.cs                  # Énumérations métier
│   └── Interfaces/                     # Contrats de services (IGponServices.cs, IRbacServices.cs)
├── Infrastructure/
│   ├── Data/
│   │   ├── ApplicationDbContext.cs     # DbContext (30+ DbSets)
│   │   └── DatabaseInitializer.cs      # Initialisation SQL idempotente
│   └── Services/                       # 11 services d'infrastructure
├── Services/                           # 3 services applicatifs
│   ├── GeminiService.cs                # Client API Google Gemini 2.0 Flash
│   ├── PlanningZoneService.cs          # Orchestration planning (Gantt, analytics, IA)
│   └── TempUploadCleanupService.cs     # Nettoyage uploads temporaires (IHostedService)
├── ViewModels/                         # VMs pour les vues
├── Views/                              # 21 dossiers de vues Razor
├── ViewComponents/                     # Composants réutilisables
├── wwwroot/
│   ├── css/                            # Design system telecom (NOC v3)
│   └── js/                             # gpon-fileui.js, gpon-architecture-filters.js
├── uploads/                            # Stockage fichiers (hors wwwroot)
└── appsettings.json                    # Configuration (clé Gemini incluse — voir §18)
```

---

## 3. Modèle de Données — Hiérarchie GPON

```
Client
  └─ Projet (Statut: EnCours | Termine | Suspendu, Progression %)
      └─ Zone (coordonnées GPS, Progression %)
          ├─ OLT (adresse IP, NbrePorts, IsTracked=false par défaut)
          │   └─ FDT (coordonnées GPS, IsTracked=true)
          │       ├─ Splitter (TypeSplitter: x8 bâtiments / x64 villas, Quantite)
          │       ├─ FAT (Capacité 8-16, coordonnées GPS, IsTracked=true)
          │       └─ BPI (Capacité 4-8, coordonnées GPS, IsTracked=true)
          │           └─ BoitierEtage (Etage, Capacité, coordonnées GPS, IsTracked=true)
          ├─ Fibre (stock zone — Nom auto: "{coreCount}/{indice}", IsTracked=true par défaut)
          └─ Chambre (infrastructure souterraine, coordonnées GPS)
```

**Note sur BoitierEtage :** La propriété `IsActive` a été supprimée. L'entité utilise uniquement
`IsTracked` (default `true`) pour contrôler l'inclusion dans le calcul de progression.

**Note sur Fibre (Phase A) :** Modèle "stock zone" — une fibre appartient directement à une Zone
(pas de navigation Source/Cible). Champs : `ZoneId`, `TypeFibre` (FO_4=1…FO_144=8), `Indice`
(auto-incrémenté par type dans la zone), `Nom` (auto-calculé `"{coreCount}/{indice}"`, ex:
`"144/1"`), `Label` (optionnel), `Longueur` (obligatoire > 0, en km), `IsTracked` (default
`true`). Index UNIQUE sur `(ZoneId, TypeFibre, Indice)`.

**Entités de workflow :**
- `Validation` — Validation terrain par technicien (EnAttente/Valide/Rejete)
- `Resource` — Fichiers joints (plans, photos, docs) avec métadonnées
- `DeletionRequest` — Workflow suppression fichiers (approbation superviseur)
- `UserProjectAssignment` — Affectation utilisateur/projet (UserId, ProjetId, ZoneId, IsActive)
- `ApprovalRequest` — Workflow d'approbation actions destructives
- `AuditLog` — Journal d'audit immuable (snapshot NomTech/PrenomTech, Description auto-générée,
  raison utilisateur non persistée — gap identifié)

**Entités planning :**
- `PlanningZone` — Métadonnées planning par zone : `ProjetId`, `ZoneId`, `GanttJson`,
  `Description`, `GaussJson`, `PerteJson`, `MarkovJson`, `IaAnalyseJson`, `LastIaCallAt`
  (cooldown 15 min), `VersionToken` (détection conflits édition simultanée)
- `TodoListeProjet` — Tâches au niveau projet (ProjetId, ZoneId, Statut)
- `TodoListeZone` — Tâches au niveau zone (ZoneId, EquipementType, EquipementId, Nom, Statut)

**Entités notifications :**
- `Notification` — Alerte in-app : UserId (FK CASCADE), Title, Message, EntityType, EntityId,
  IsAcknowledgement, IsRead, CreatedAt, ReadAt. Index sur (UserId, IsRead) et (CreatedAt)
- `Greeting` — Salutations entre utilisateurs : FromUserId (FK RESTRICT), ToUserId (FK CASCADE),
  GreetedAt. Index unique `UX_Greetings_FromTo` sur (FromUserId, ToUserId) — anti-spam

**Entités sécurité :**
- `NetworkAlert`, `SecurityEvent`, `TrafficCapture`, `MaliciousOlt`, `AttackSimulation`

---

## 4. Système RBAC (Contrôle d'Accès)

### 3 rôles Identity

| Rôle | Accès |
|------|-------|
| **Superviseur** | Accès total (admin système) — tous projets, gestion users, approbations |
| **Membre** | Accès aux projets/zones assignés uniquement — lecture + écriture selon PosteType |
| **Visiteur** | Lecture seule, filtré par ClientId — ne voit que les projets de son client |

### PosteTypes des utilisateurs

| PosteType | Rôle associé | Permissions fichiers |
|-----------|--------------|----------------------|
| `Administrateur` | Superviseur | Upload, suppression directe, approbation DeletionRequests |
| `ChefProjet` | Membre | Upload, suppression directe des fichiers de ses projets |
| `TechDessin` | Membre | Upload, demande de suppression (DeletionRequest) |
| `TechTerrain` | Membre | Accès terrain principalement lecture, peut valider équipements |
| `Lecteur` | Visiteur | Lecture seule |

### Implémentation

Classe abstraite `RbacControllerBase` fournit à tous les contrôleurs :
- `CurrentUserId` — extrait du ClaimsPrincipal
- `IsSuperviseur`, `IsVisiteur`, `IsMembre` — helpers rôle
- `AccessibleProjetIdsAsync()` — filtre les projets selon le rôle
- `CanWriteAsync(projetId)` — vérifie la permission d'écriture sur un projet
- `DenyVisiteur()` — interdit les endpoints de modification aux Visiteurs
- `ProjetIdFromFibreAsync()` — résolution projetId depuis une fibre (symétrie architecturale)

Les boutons Create/Edit/Delete sont masqués côté UI pour les Visiteurs via CSS
(`display:none !important`).

---

## 5. Services Métier (14 services DI)

### Services d'infrastructure (`Infrastructure/Services/`)

| Service | Responsabilité |
|---------|---------------|
| `DashboardService` | Agrégation métriques équipements par client/projet |
| `SecurityService` | Alertes réseau, captures trafic, OLTs malveillants (paginé) |
| `TreeService` | Arbre topologique réseau pour vue Architecture GPON (eager-loaded) |
| `FibreService` | CRUD fibres optiques (scoped par zone) |
| `ValidationService` | CRUD validations terrain |
| `SplitterService` | CRUD splitters optiques (ratios 1:8 et 1:64) |
| `AttackSimulationService` | Lancement/suivi simulations d'attaque (paginé) |
| `ProgressionService` | Calcul progression zones/projets + sync TodoListeZone |
| `UserProjectAssignmentService` | Gestion RBAC projet-utilisateur, filtre accessibilité |
| `AuditLogService` | Journal d'audit immuable avec snapshot technicien |
| `ApprovalService` | Workflow approbation (Pending=0 / Approved=1 / Rejected=2) |
| `NotificationService` | Notifications in-app : envoi unitaire (`SendAsync`), bulk (`SendToManyAsync`), marquage lu, ACK auto vers ChefProjet + Admins, badge (`GetUnreadCountAsync`) |

### Services applicatifs (`Services/`)

| Service | Responsabilité |
|---------|---------------|
| `GeminiService` | Client HTTP vers Google Gemini 2.0 Flash — analyse risques/planification |
| `PlanningZoneService` | Orchestration planning : Gantt, analytics, IA, version tokens |
| `TempUploadCleanupService` | Nettoyage fichiers temporaires (IHostedService background) |

---

## 6. Module Planning & Intelligence Artificielle

### Vue d'ensemble

Le module Planning (`PlanningController` + `PlanningZoneService`) permet de gérer la
planification Gantt par zone, d'exécuter des analyses statistiques avancées et de solliciter
une analyse IA via Google Gemini.

### Endpoints PlanningController

| Action | Méthode | Description |
|--------|---------|-------------|
| `Index` | GET | Vue principale planning, sélecteur projet/zone |
| `LoadZoneCore` | GET (AJAX) | Charge Gantt + todos + dates sans analytics |
| `LoadZoneAnalytics` | GET (AJAX) | Charge Gauss, Perte, Markov, résultat IA (lazy) |
| `SaveGantt` | POST (AJAX) | Sauvegarde blocs Gantt + détection conflits (VersionToken) |
| `SaveDescription` | POST (AJAX) | Sauvegarde description zone |
| `CallIa` | POST (AJAX) | Déclenche analyse Gemini (cooldown 15 min) |
| `GetZonesByProjet` | GET (AJAX) | Liste des zones d'un projet pour sélecteur |

### Stratégie de chargement (Lazy Analytics)

```
LoadZoneCore      → Gantt + Todos + DateRange   (rapide, toujours chargé)
LoadZoneAnalytics → Gauss + Perte + Markov + IaAnalyse  (lazy, sur demande)
```

Cette séparation minimise le temps de chargement initial de la vue Planning.

### Analytics disponibles

| Analytique | Description |
|------------|-------------|
| **Gauss** | Distribution normale des durées de tâches (mean, stddev, courbe) |
| **Perte** | Analyse de perte/risque par segment du Gantt |
| **Markov** | Chaînes de Markov pour probabilités de transition des statuts de tâches |

### Détection de conflits (VersionToken)

Chaque `PlanningZone` possède un `VersionToken` (GUID). Lors d'un `SaveGantt` :
1. Le client envoie le token qu'il a reçu au chargement
2. Le serveur compare avec le token en base
3. Si différent → conflit détecté → erreur retournée au client
4. Si identique → sauvegarde + nouveau token généré

Cela protège les éditions simultanées sans nécessiter de lock pessimiste.

### Intégration IA — GeminiService

**API :** Google Gemini 2.0 Flash
**Endpoint :** `https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent`
**Timeout :** 30 secondes
**Cooldown :** 15 minutes entre appels par zone (stocké dans `PlanningZone.LastIaCallAt`)

**Données envoyées à l'IA :**
- Nom de zone, types et quantités d'équipements
- Blocs Gantt planifiés (durées, séquences)
- Tâches Todo (statuts actuels)
- Description terrain saisie par l'utilisateur

**Protection prompt injection :** le contenu utilisateur est encapsulé dans des tags XML
sémantiques avant envoi.

**Résultat `IaAnalyseResult` (JSON) :**
```json
{
  "RisqueScore": "1-100",
  "FacteurPositif": ["item1", "item2"],
  "FacteurNegatif": ["risque1", "risque2"],
  "DelaiAjusteDays": 42,
  "ProbabiliteRetard": "0.0-1.0",
  "Commentaire": "explication narrative",
  "GanttAjuste": [{ "Entite": "...", "DebutJour": 0, "DureeJours": 5 }]
}
```

**Comportement non-fatal :** un échec Gemini ne bloque pas le Planning — retourne `null`,
loggé via `ILogger<GeminiService>`. Non configuré = retour null silencieux.

---

## 7. Système de Progression (REV4 "Cascade Absolu")

1. Chaque équipement tracké (`IsTracked=true`) génère une entrée `TodoListeZone`
2. Les techniciens marquent les tâches : NonFait → EnCours → Termine
3. `RecalcZoneProgression()` = (tâches Termine / total) × 100%
4. `RecalcProjetProgression()` = moyenne des progressions zones
5. Zone à 100% → auto-marquée Termine ; < 100% → revert EnCours

**Équipements trackés par `SyncTodoZone` :** OLT, FDT, FAT, BPI, BoitierEtage, **Fibre** (Phase A)
**Statut initial :** OLT → `Termine` (pré-installé) ; tous les autres (dont Fibre) → `NonFait`
**Ordre d'affichage dans la TodoListe :** OLT → FDT → FAT → BPI → BE → Fibre (tri custom
`TodoController`)

---

## 8. Architecture AJAX Modal Hybride (P24)

Décision architecturale majeure : les opérations CRUD utilisent un **pattern modale AJAX hybride**.

### Fonctionnement

1. **Create/Edit** s'ouvrent dans une **modale overlay** (`#sg-modal-overlay` + `.gpon-modal`)
2. Les formulaires sont des **templates HTML cachés** (`#template-create-*`, `#template-edit-*`)
   clonés dynamiquement dans `#sg-active-form`
3. La soumission est interceptée en JS → `fetch()` avec header `X-Requested-With: XMLHttpRequest`
4. Le contrôleur détecte AJAX et retourne du **JSON** :
   - Succès : `{ success: true }` → reload page
   - Erreur : `{ success: false, errors: { fieldName: "message" } }` → affichage inline via
     `data-valmsg-for`
5. Les champs Edit sont pré-remplis via les `data-*` attributes du bouton déclencheur
6. L'upload de fichiers est intégré dans la modale (`initFileZone('create-file-zone', 'temp')`)

### Pattern répliqué dans

- `Views/Projets/Index.cshtml`
- `Views/Zones/Index.cshtml`
- `Views/BoitiersEtage/Index.cshtml`
- Et autres vues CRUD

---

## 9. Patterns de Suppression (deux niveaux)

L'application utilise **deux mécanismes de suppression distincts** :

### 9a. Listener global `_Layout.cshtml` (toutes les entités)

Défini dans `Views/Shared/_Layout.cshtml`, ce listener intercepte **tout** formulaire dont
l'action contient `/Delete` :

```javascript
document.addEventListener('submit', function(e) {
  const form = e.target;
  if (!(form instanceof HTMLFormElement)) return;
  if (!/\/Delete/i.test(form.action)) return;
  // Crée un <input hidden name="reason"> si absent
  // Prompt "Raison obligatoire pour cette suppression :"
  // Si vide → preventDefault (annule la suppression)
});
```

S'applique à : OLTs, FDTs, FATs, BPIs, BoitiersEtage, Clients, Fibres — toute entité avec
un `<form>` standard de suppression.

### 9b. DELETEGUARD (Zones uniquement)

L'attribut `DELETEGUARD` n'est utilisé que sur `Views/Zones/Index.cshtml`. Son handler JS :
- Appelle `e.stopImmediatePropagation()` pour **bloquer le listener global** (évite le double prompt)
- Prompt la raison + l'ajoute au FormData (`fd.append('reason', reason.trim())`)
- Envoie en AJAX avec vérification des ressources associées (`needsConfirmation`)
- Gère la confirmation en deux étapes si fichiers attachés

`Views/Projets/Index.cshtml` contient aussi un handler `form[DELETEGUARD]` mais **sans prompt
de raison** — il gère uniquement la confirmation fichiers.

### Point critique : la raison n'est PAS stockée

Le prompt collecte le texte côté frontend, mais **aucun contrôleur ne l'accepte en paramètre** :

```csharp
// Signatures Delete — pas de "reason" :
public async Task<IActionResult> Delete(int id)                         // OLTs, FDTs, FATs, etc.
public async Task<IActionResult> Delete(int id, bool confirmed = false) // Projets, Zones
```

La `Description` de l'AuditLog est **auto-générée en C#** — la saisie utilisateur est collectée
mais jamais persistée. **Gap fonctionnel à combler.**

### Redirect sans filtre

Après suppression → `RedirectToAction(nameof(Index))` sans conserver les filtres de recherche.

### Transaction sécurisée (Projets/Zones)

Pour les entités avec ressources : `ExecutionStrategy` + transaction explicite. La suppression
physique des fichiers se fait APRÈS le `SaveChanges()` réussi.

---

## 10. DatabaseInitializer — Alternative aux Migrations EF

**Fichier :** `Infrastructure/Data/DatabaseInitializer.cs`

Au lieu des migrations EF Core, le schéma est géré via des **commandes SQL brutes idempotentes**
exécutées au démarrage (`Program.cs` → `DatabaseInitializer.InitializeAsync(db)`).

### Stratégie

1. `db.Database.EnsureCreated()` crée le schéma initial depuis les entités EF
2. `DatabaseInitializer` applique des **ALTER TABLE** conditionnels (`IF NOT EXISTS`) :

| Méthode | Action |
|---------|--------|
| `AddClientContactColumns()` | Ajoute Representateur, Tel, Email aux Clients |
| `AddIsTrackedColumns()` | Ajoute `IsTracked` bit sur Olts (DEFAULT 0), Fdts/Fats/Bpis/BE (DEFAULT 1) |
| `AddResourceMetadataColumns()` | Ajoute UploadedByUserId, UploadedAt, FileSize, FileExtension, ContentType |
| `CreateDeletionRequestsTable()` | Crée la table DeletionRequests avec FK et index |
| `AddProjetProgression()` | Ajoute Progression decimal(5,2) aux Projets |
| `AddZoneProgression()` | Ajoute Progression decimal(5,2) aux Zones |
| `CreateTodoListeProjetTable()` | Crée table avec FK CASCADE sur ProjetId |
| `CreateTodoListeZoneTable()` | Crée table avec FK CASCADE sur ZoneId + index composites |
| `CreatePlanningZonesTable()` | Crée table PlanningZones avec FK, VersionToken, champs IA |
| `CreateNotificationsTable()` | Crée table Notifications avec FK CASCADE, 2 index (UserId+IsRead, CreatedAt) |
| `CreateGreetingsTable()` | Crée table Greetings avec FK RESTRICT/CASCADE, index unique (FromUserId, ToUserId) |

### Avantages

- Pas de dossier Migrations à maintenir
- Chaque ajout est idempotent (safe à relancer)
- Schéma initial propre via EF + évolutions contrôlées via SQL
- Adapté à un déploiement monoposte sans processus de migration complexe

### Cas spécial Phase A — Table Fibres (Program.cs)

Lors de l'ajout du nouveau schéma Fibre (suppression Source/Cible, ajout Indice/Label/IsTracked),
`EnsureCreated()` ne pouvant pas modifier une table existante, la gestion du schéma Fibres est
faite directement dans `Program.cs` (avant `EnsureCreated()`) :

```sql
-- 1. DROP si ancien schéma détecté (idempotent)
IF EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
           WHERE TABLE_NAME='Fibres' AND COLUMN_NAME='SourceEquipementType')
    DROP TABLE Fibres

-- 2. CREATE si manquante
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='Fibres')
    CREATE TABLE [Fibres] (...) + index ZoneId + UNIQUE (ZoneId, TypeFibre, Indice)
```

**Règle générale établie :** Pour tout schéma incompatible avec `EnsureCreated`, utiliser ce
pattern DROP conditionnel + CREATE TABLE idempotent dans `Program.cs`, jamais d'ALTER TABLE.

---

## 11. Convention AuditLog

Le champ `AuditLog.Description` (Required, max 2000 chars) est **auto-généré en C#** :

- **Create** : `"Projet créé: {Nom}"`
- **Update** : `"Projet modifié: {Nom}"`
- **Delete** : `"Projet supprimé: {Nom} · {N} fichier(s)"`
- **DeleteWithFiles** : ActionType distinct pour les suppressions avec fichiers associés

**Important :** La Description ne contient PAS la raison saisie par l'utilisateur lors du
prompt de suppression (voir §9 — gap fonctionnel).

Le `AuditLog` inclut un **snapshot technicien** (`NomTech`, `PrenomTech`) pour conserver
l'identité même si le compte est supprimé ultérieurement (FK SetNull).

---

## 12. Gestion de Fichiers

- **Upload temporaire** : `/uploads/temp/{sessionGuid}/` (max 20 fichiers, 200 Mo)
- **Stockage final** : `/uploads/projets/{projetId}/` ou `.../zones/{zoneId}/`
- **Suppression** : Workflow `DeletionRequest` → approbation superviseur → suppression physique
- **Types autorisés** : images (jpg/png/gif/bmp/webp/tiff/svg), PDF, Word, PowerPoint, Excel,
  DWG (CAD)
- **Taille max** : 50 Mo par fichier
- **Stockage hors wwwroot** : empêche l'accès direct par URL

---

## 13. Module Sécurité

- **Alertes réseau** : 3 niveaux (Info / Warning / Critical), entité `NetworkAlert`
- **Détection OLTs malveillants** : Entité `MaliciousOlt` (OltId, Reason, DetectedAt)
- **Simulations d'attaque** : Niveaux de risque (Faible/Moyen/Élevé/Critique), entité
  `AttackSimulation` (statuts : Pending / Running / Completed)
- **Captures trafic** : Snapshots réseau (`TrafficCapture`)
- **Événements sécurité** : Journalisation `SecurityEvent`

Le `SecurityController` fournit des vues dédiées : dashboard général, liste simulations,
formulaire lancement simulation, vue OLTs malveillants, vue alertes.

---

## 14. Frontend — Design System Télécom

**Thème "NOC v3"** avec variables CSS :

```css
--color-telecom-blue: #1e3a8a    /* Primaire */
--color-fiber-orange: #ea580c    /* Accent */
--color-status-online: #10b981   /* Succès */
--color-status-offline: #ef4444  /* Danger */
--color-status-warning: #f59e0b  /* Avertissement */
```

**Composants UI :**
- Topbar + Sidebar collapsible
- Modales AJAX hybrides (pattern P24)
- Tables filtrables
- Badges statut
- Barres de progression
- Dark mode (localStorage)
- Charts.js pour analytics (distribution Gauss, Markov)

**JavaScript statique :**
- `gpon-fileui.js` — Système d'upload drag-and-drop (modes temp/ajax)
- `gpon-architecture-filters.js` — Filtrage de l'arbre d'architecture GPON

**JavaScript inline (par vue) :** AJAX, gestion formulaires, thème, sidebar, Chart.js.
Pas de framework JS — Vanilla ES6+ uniquement.

---

## 15. Mode Kiosk

- Lancement automatique de Edge en plein écran au démarrage de l'application
- Profil isolé dans `%TEMP%\SmartGPON_Kiosk`
- Gestion des processus zombies (nettoyage PowerShell)
- Bouton d'arrêt dans la topbar (`ShutdownController`)
- Conçu pour terminaux terrain dédiés (pas de navigation libre)

---

## 16. Données de Test (Seed)

**4 utilisateurs créés au premier démarrage :**

| Email | Mot de passe | Rôle / PosteType |
|-------|-------------|-----------------|
| `admin@smartgpon.local` | `Admin@123456` | Superviseur / Administrateur |
| `chef@smartgpon.local` | `Chef@123456` | Membre / ChefProjet |
| `dessin@smartgpon.local` | `Dessin@123456` | Membre / TechDessin |
| `visiteur@smartgpon.local` | `Visit@123456` | Visiteur / Lecteur |

**Données métier seed :** 3 clients (Algérie Télécom, Mobilis, Djezzy Fibre), 3 projets,
5 zones, 4 OLTs, 5 FDTs, 5 FATs, 5 BPIs avec affectations RBAC complètes.

---

## 17. Phase A — Interface Fibres Optiques (implémentée)

### Objectif

Ajouter une interface CRUD complète pour les **Lignes Fibre Optique** dans le modèle "stock zone"
: chaque fibre appartient directement à une Zone, avec nommage automatique `{coreCount}/{indice}`
(ex: `"144/1"`, `"24/3"`).

### Fichiers modifiés / créés

| Fichier | Action | Détail |
|---------|--------|--------|
| `Core/Entities/GponEntities.cs` | Modifié | Nouvelle entité Fibre (suppression Source/Cible, ajout Indice/Label/IsTracked) |
| `Infrastructure/Data/ApplicationDbContext.cs` | Modifié | Config EF : index UNIQUE (ZoneId, TypeFibre, Indice) |
| `Program.cs` | Modifié | DROP conditionnel + CREATE TABLE Fibres avant EnsureCreated |
| `ViewModels/ViewModels.cs` | Modifié | 3 VMs : FibreCreateVM (sans Nom), FibreUpdateVM, FibreDisplayVM |
| `Controllers/RbacControllerBase.cs` | Modifié | Ajout `ProjetIdFromFibreAsync()` |
| `Controllers/FibresController.cs` | Créé | CRUD complet : Index, GET/POST Create, GET/POST Edit, POST Delete |
| `Views/Fibres/Index.cshtml` | Créé | Vue AJAX Modal Hybride (pattern OLTs) |
| `Infrastructure/Services/ProgressionService.cs` | Modifié | Fibres ajoutées dans `SyncTodoZone` |
| `Controllers/TodoController.cs` | Modifié | Fibres chargées dans `GetTodoZone` + tri custom |
| `Views/Shared/_Layout.cshtml` | Modifié | Lien Fibres dans sidebar (icône `bi-bezier2`) |
| `Views/Zones/Index.cshtml` | Modifié | Bouton accès Fibres filtré par zone |

### Règles métier

- **Auto-naming** : `FibresController.CoreCount(TypeFibre)` → `"{coreCount}/{maxIndice+1}"` au CREATE
- **Recalcul si TypeFibre change** à l'EDIT : nouvel Indice calculé parmi les fibres du même type
- **IsTracked** : contrôle l'inclusion dans TodoListeZone (défaut `true`)
- **Longueur** : obligatoire > 0 (`[Range(0.01, ...)]` + `required` HTML)
- **Delete** : listener global `_Layout` (pas de DELETEGUARD) + `SyncTodoZone` après suppression
- **Badge TodoListe** : `FBR` (valeur 6 dans `typeLabel()` JS)

---

## 18. Système de Notifications In-App

### Architecture

| Composant | Responsabilité |
|-----------|---------------|
| `NotificationService` | Service DI — logique d'envoi, lecture, marquage, ACK |
| `NotificationsController` | Endpoints MVC + AJAX — popup, index, greet, mark read |

**Interface `INotificationService` :**
- `SendAsync(userId, title, message, entityType?, entityId?, isAcknowledgement?)` — envoi unitaire
- `SendToManyAsync(userIds, title, message, entityType?, entityId?)` — envoi bulk
- `GetUnreadAsync(userId)` — pour le panneau popup
- `GetRecentAsync(userId, count)` — pour la page Index
- `MarkAsReadAsync(notificationId, userId)` — marque lu + déclenche ACK si applicable
- `MarkAllAsReadAsync(userId)` — marque tout lu
- `GetUnreadCountAsync(userId)` — badge cloche

### Garantie IsActive

Filtrage enforced au niveau service — aucune notification ne peut atteindre un utilisateur inactif :
- `SendAsync` : `AnyAsync(u.Id == userId && u.IsActive)` — retour silencieux si inactif
- `SendToManyAsync` : `Where(u.IsActive)` avant insertion bulk

### Convention EntityType

| Valeur | Contexte |
|--------|---------|
| `"User:{guid}"` | Notification "Nouveau membre" — contient l'ID du nouveau user pour afficher [Saluer] |
| `"Assignment"` | Affectation créée/supprimée — déclenche ACK à la lecture |
| `"Approval"` | Demande d'approbation (ApprovalRequest) |
| `"DeletionRequest"` | Demande de suppression fichier |
| `"Projet"` | Changement de statut projet |
| `"Resource"` | Upload ou suppression fichier |

**Note critique :** Le format `"User:{guid}"` est obligatoire (pas juste `"User"`) — `MapToVm` utilise
`n.EntityType.StartsWith("User:")` pour décider d'afficher le bouton [Saluer en retour].

### Mécanisme ACK (Accusé de Réception)

Quand un utilisateur lit une notification `EntityType == "Assignment"` :
1. `MarkAsReadAsync` détecte `!IsAcknowledgement && EntityType == "Assignment"`
2. Récupère les ChefProjet **affectés au projet** + tous les **Administrateurs actifs**
3. Envoie une notification `IsAcknowledgement=true` à chacun ("Notification lue")
4. Les ACK ne génèrent pas de nouvel ACK (boucle infinie évitée par le flag)

### Anti-Spam Greetings

Index unique `UX_Greetings_FromTo` sur `(FromUserId, ToUserId)` — un utilisateur ne peut saluer
le même destinataire qu'une seule fois. Tentative dupliquée → exception SQL interceptée.

### Polling JS (Badge)

Fetch toutes les **60 secondes** vers `GET /Notifications/UnreadCount` — met à jour le badge
de la cloche sans rechargement de page. Implémenté en Vanilla JS dans `_Layout.cshtml`.

### Tableau complet des déclencheurs

| Déclencheur | Contrôleur | Destinataires |
|---|---|---|
| Nouveau membre créé | `UsersController` | Tous les utilisateurs actifs |
| Salut envoyé | `NotificationsController` | Le destinataire |
| Affectation créée | `AssignmentsController` | L'utilisateur affecté |
| Affectation supprimée | `AssignmentsController` | L'utilisateur désaffecté |
| Notification lue (assignment) | `NotificationService` | ChefProjet du projet + Admins |
| Statut projet modifié | `ProjetsController` | Affectés du projet + Admins (hors auteur) |
| Statut zone modifié | `TodoController` | Affectés du projet (hors auteur) |
| Fichier uploadé | `ResourcesController` | Autres TechDessin de la zone |
| Fichier supprimé | `ResourcesController` | L'uploadeur (si différent de l'auteur) |
| ApprovalRequest créée | `AssignmentsController` | Tous les Administrateurs actifs |
| DeletionRequest créée | `ResourcesController` | ChefProjet du projet + Administrateurs (hors demandeur) |
| Demande approuvée | `ApprovalsController` | Le demandeur |
| Demande rejetée | `ApprovalsController` | Le demandeur |

---

## 19. Points d'Attention / Axes d'Amélioration

| Catégorie | Constat |
|-----------|---------|
| **Gap fonctionnel** | Raison de suppression saisie par l'utilisateur jamais persistée dans l'AuditLog |
| **Gap UX** | Filtres de recherche non préservés après une suppression (`RedirectToAction(Index)`) |
| **Sécurité config** | `GeminiApiKey` en clair dans `appsettings.json` — à migrer vers variable d'environnement ou secrets manager |
| **Credentials seed** | Mots de passe seed faibles (`Admin@123456`) — à changer immédiatement en production |
| **Tests** | Aucun test unitaire ni d'intégration (pas de projet .Tests) |
| **Limitation notifs** | `Greet` ne vérifie pas `IsActive` sur l'émetteur (`CurrentUserId`) — un utilisateur inactif connecté pourrait envoyer un salut ; seul le destinataire est vérifié côté service |
| **Divergence notifs** | "Un technicien a été ajouté" n'est pas envoyé au ChefProjet B — seul l'utilisateur directement affecté reçoit la notification d'affectation |
| **CI/CD** | Aucun pipeline (pas de Dockerfile, pas de GitHub Actions) |
| **Migrations** | Pas d'EF Migrations — schéma via `EnsureCreated` + `DatabaseInitializer` SQL idempotent |
| **i18n** | Interface en français uniquement, textes hardcodés |
| **HTTPS** | Serveur en HTTP uniquement (localhost:5000) |
| **API REST** | Pas d'API séparée — MVC server-rendered + endpoints AJAX modaux |
| **Scalabilité** | SQL Server local, pas de cache distribué, session en mémoire |
| **2FA** | Authentification à facteur unique uniquement |

---

## Résumé

SmartGPON est une application **monolithique MVC robuste et fonctionnelle** pour la gestion de
déploiements FTTH/GPON. Elle couvre l'ensemble du cycle de vie : de la planification des projets
à l'installation terrain, avec :

- **Architecture AJAX Modal hybride** (P24) pour un UX fluide sans rechargement de page
- **Suppression à deux niveaux** : listener global `_Layout` + DELETEGUARD spécialisé (Zones),
  avec un gap sur la persistance de la raison utilisateur
- **DatabaseInitializer + Program.cs** comme alternative pragmatique aux migrations EF Core
  (pattern DROP conditionnel + CREATE TABLE idempotent)
- **Système de progression REV4** "Cascade Absolu" — 6 types d'équipements trackés
  (OLT, FDT, FAT, BPI, BoitierEtage, Fibre)
- **RBAC granulaire** à 3 niveaux (rôles Identity + PosteType + affectations projet)
- **Module Planning & IA** (dernier ajout) : Gantt par zone, analytics statistiques
  (Gauss/Markov/Perte), intégration Google Gemini 2.0 Flash avec cooldown, détection de
  conflits par VersionToken
- **Audit immuable** avec snapshots technicien et descriptions auto-générées
- **Module sécurité** avec simulations d'attaque et détection OLTs malveillants
- **Phase A (Fibres)** — Interface CRUD stock zone avec auto-naming, IsTracked,
  intégration TodoListe
- **Système de notifications in-app** — 13 déclencheurs, polling 60s, ACK automatique,
  garantie IsActive au niveau service, salutations anti-spam

L'application est optimisée pour un déploiement en mode kiosk sur des postes terrain dans un
contexte télécom algérien.
