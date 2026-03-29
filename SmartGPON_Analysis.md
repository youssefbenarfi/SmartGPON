# Analyse Complète de SmartGPON

## Contexte

SmartGPON est une **application web ASP.NET Core 8.0 MVC** de gestion d'infrastructure réseau GPON (Gigabit Passive Optical Network) / FTTH, conçue pour des opérateurs télécoms algériens. Elle permet de planifier, déployer et superviser des projets de fibre optique avec contrôle d'accès, audit, workflows d'approbation et monitoring de sécurité.

---

## 1. Stack Technique

| Couche | Technologie |
|--------|-------------|
| **Backend** | ASP.NET Core 8.0 (MVC + Razor Views) |
| **ORM** | Entity Framework Core 8.0 |
| **Base de données** | SQL Server (connexion locale Windows Auth, `MultipleActiveResultSets=false`) |
| **Authentification** | ASP.NET Identity (cookies, 8h sliding) |
| **Frontend** | Bootstrap 5.3.3 + Bootstrap Icons + Vanilla JS |
| **Charts** | Chart.js 4.4.4 |
| **Hébergement** | Kestrel (http://localhost:5000) + mode Kiosk Edge |
| **Langue** | Français uniquement (pas d'i18n) |

**Dépendances NuGet :**
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 8.0.0
- `Microsoft.EntityFrameworkCore.SqlServer` 8.0.0
- `Microsoft.EntityFrameworkCore.Tools` 8.0.0
- `Microsoft.Extensions.Caching.Memory` 8.0.1

**Note :** `MultipleActiveResultSets=false` — volontairement désactivé pour compatibilité avec les transactions EF Core (évite les conflits de result sets multiples sur une même connexion).

---

## 2. Architecture & Structure du Projet

```
SmartGPON/
├── Program.cs                          # Point d'entrée, DI, middleware, seed
├── Controllers/                        # 19 contrôleurs MVC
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
│   ├── UsersController.cs              # Gestion utilisateurs
│   ├── ResourcesController.cs          # Upload/download/suppression fichiers
│   ├── TodoController.cs               # Listes de tâches progression
│   ├── ApprovalsAuditControllers.cs    # Approbations + journal d'audit
│   ├── NotificationsController.cs      # Notifications temps réel
│   └── ShutdownController.cs           # Arrêt mode kiosk
├── Core/
│   ├── Entities/GponEntities.cs        # 19 entités EF Core
│   ├── Enums/Enums.cs                  # Énumérations métier
│   └── Interfaces/                     # Contrats de services
├── Infrastructure/
│   ├── Data/
│   │   ├── ApplicationDbContext.cs     # DbContext (30+ DbSets)
│   │   └── DatabaseInitializer.cs      # Initialisation SQL idempotente (alternative aux migrations)
│   └── Services/                       # Implémentations des services
├── ViewModels/                         # VMs pour les vues
├── Views/                              # 21 dossiers de vues Razor
├── ViewComponents/                     # Composants réutilisables
├── wwwroot/
│   ├── css/                            # Design system telecom (NOC v3)
│   └── js/                             # gpon-fileui.js, gpon-architecture-filters.js
├── uploads/                            # Stockage fichiers
└── appsettings.json                    # Configuration
```

---

## 3. Modèle de Données — Hiérarchie GPON

```
Client
  └─ Projet (Statut: EnCours | Termine | Suspendu)
      └─ Zone (coordonnées GPS, Progression %)
          ├─ OLT (adresse IP, IsTracked=false par défaut)
          │   ├─ FDT (coordonnées GPS, IsTracked=true)
          │   │   ├─ Splitter (x8 bâtiments / x64 villas)
          │   │   ├─ FAT (capacité 8-16, IsTracked=true)
          │   │   └─ BPI (capacité 4-8, IsTracked=true)
          │   │       └─ BoitierEtage (étages multiples, IsTracked=true)
          ├─ Fibre (stock zone — Nom auto: "{coreCount}/{indice}", IsTracked=true par défaut)
          └─ Chambre (infrastructure souterraine)
```

**Note sur BoitierEtage :** La propriété `IsActive` a été supprimée. L'entité utilise uniquement `IsTracked` (default `true`) pour contrôler si l'équipement compte dans le calcul de progression.

**Note sur Fibre (Phase A) :** Modèle "stock zone" — une fibre appartient directement à une Zone (pas de navigation Source/Cible). Champs : `ZoneId`, `TypeFibre` (FO_4=1…FO_144=8), `Indice` (auto-incrémenté par type dans la zone), `Nom` (auto-calculé `"{coreCount}/{indice}"`, ex: `"144/1"`), `Label` (optionnel), `Longueur` (obligatoire > 0), `IsTracked` (default `true`). Index UNIQUE sur `(ZoneId, TypeFibre, Indice)`.

**Entités complémentaires :**
- `Validation` — Validation terrain (EnAttente/Valide/Rejete)
- `Resource` — Fichiers joints (plans, photos, docs)
- `DeletionRequest` — Workflow suppression fichiers
- `UserProjectAssignment` — Affectation utilisateur/projet
- `ApprovalRequest` — Workflow d'approbation actions destructives
- `AuditLog` — Journal d'audit immuable (Description auto-générée en C#, raison utilisateur non persistée — gap identifié)
- `NetworkAlert`, `SecurityEvent`, `TrafficCapture`, `MaliciousOlt`, `AttackSimulation` — Module sécurité
- `TodoListeProjet`, `TodoListeZone` — Suivi de progression

---

## 4. Système RBAC (Contrôle d'Accès)

**3 rôles Identity :**
| Rôle | Accès |
|------|-------|
| **Superviseur** | Accès total (admin système) |
| **Membre** | Accès aux projets assignés uniquement |
| **Visiteur** | Lecture seule, filtré par ClientId |

**3 types d'affectation projet :**
- `ChefProjet` — Chef de projet (gestion complète)
- `TechTerrain` — Technicien terrain (peut être affecté par zone)
- `TechDessin` — Technicien dessin

**Implémentation :** Classe abstraite `RbacControllerBase` fournit `CanWriteAsync()`, `DenyVisiteur()`, `AccessibleProjetIdsAsync()` à tous les contrôleurs.

---

## 5. Services Métier (11 services DI)

| Service | Responsabilité |
|---------|---------------|
| `DashboardService` | Agrégation métriques équipements par client/projet |
| `SecurityService` | Alertes réseau, captures trafic, OLTs malveillants |
| `TreeService` | Arbre topologique réseau pour vue Architecture GPON |
| `FibreService` | CRUD connexions fibre |
| `ValidationService` | CRUD validations terrain |
| `SplitterService` | CRUD splitters optiques |
| `AttackSimulationService` | Lancement/suivi simulations d'attaque |
| `ProgressionService` | **Calcul progression** zones/projets + sync todos |
| `UserProjectAssignmentService` | Gestion RBAC projet-utilisateur |
| `AuditLogService` | Journal d'audit immuable |
| `ApprovalService` | Workflow approbation (créer/approuver/rejeter) |

---

## 6. Système de Progression (REV4 "Cascade Absolu")

1. Chaque équipement tracké (`IsTracked=true`) génère une entrée `TodoListeZone`
2. Les techniciens marquent les tâches : NonFait → EnCours → Termine
3. `RecalcZoneProgression()` = (tâches Termine / total) × 100%
4. `RecalcProjetProgression()` = moyenne des progressions zones
5. Zone à 100% → auto-marquée Termine ; < 100% → revert EnCours

**Équipements trackés par `SyncTodoZone` :** OLT, FDT, FAT, BPI, BoitierEtage, **Fibre** (Phase A)
**Statut initial :** OLT → `Termine` (pré-installé) ; tous les autres (dont Fibre) → `NonFait`
**Ordre d'affichage dans la TodoListe :** OLT → FDT → FAT → BPI → BE → Fibre (en dernier, tri custom `TodoController`)

---

## 7. Architecture AJAX Modal Hybride (P24)

Décision architecturale majeure : les opérations CRUD utilisent un **pattern modale AJAX hybride**.

### Fonctionnement

1. **Create/Edit** s'ouvrent dans une **modale overlay** (`#sg-modal-overlay` + `.gpon-modal`)
2. Les formulaires sont des **templates HTML cachés** (`#template-create-*`, `#template-edit-*`) clonés dynamiquement dans `#sg-active-form`
3. La soumission est interceptée en JS → `fetch()` avec header `X-Requested-With: XMLHttpRequest`
4. Le contrôleur détecte AJAX et retourne du **JSON** :
   - Succès : `{ success: true }` → reload page
   - Erreur : `{ success: false, errors: { fieldName: "message" } }` → affichage inline via `data-valmsg-for`
5. Les champs Edit sont pré-remplis via les `data-*` attributes du bouton déclencheur
6. L'upload de fichiers est intégré dans la modale (`initFileZone('create-file-zone', 'temp')`)

### Pattern répliqué dans
- `Views/Projets/Index.cshtml`
- `Views/Zones/Index.cshtml`
- `Views/BoitiersEtage/Index.cshtml`
- Et autres vues CRUD

---

## 8. Patterns de Suppression (deux niveaux)

L'application utilise **deux mécanismes de suppression distincts** :

### 8a. Listener global `_Layout.cshtml` (toutes les entités)

Défini dans `Views/Shared/_Layout.cshtml` (lignes 272-289), ce listener intercepte **tout** formulaire dont l'action contient `/Delete` :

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

Ce listener s'applique à : OLTs, FDTs, FATs, BPIs, BoitiersEtage, Clients — toute entité avec un `<form>` standard de suppression.

### 8b. DELETEGUARD (Zones uniquement)

L'attribut `DELETEGUARD` n'est utilisé que sur `Views/Zones/Index.cshtml`. Son handler JS spécialisé :
- Appelle `e.stopImmediatePropagation()` pour **bloquer le listener global** (évite le double prompt)
- Prompt la raison + l'ajoute au FormData (`fd.append('reason', reason.trim())`)
- Envoie en AJAX avec vérification des ressources associées (`needsConfirmation`)
- Gère la confirmation en deux étapes si fichiers attachés

`Views/Projets/Index.cshtml` contient aussi un handler `form[DELETEGUARD]` mais **sans prompt de raison** — il gère seulement la confirmation fichiers.

### Point critique : la raison n'est PAS stockée

Le prompt de raison (global et DELETEGUARD) collecte le texte côté frontend, mais **aucun contrôleur ne l'accepte comme paramètre** :

```csharp
// Tous les Delete ont cette signature — pas de "reason" :
public async Task<IActionResult> Delete(int id)                        // OLTs, FDTs, FATs, BPIs, etc.
public async Task<IActionResult> Delete(int id, bool confirmed = false) // Projets, Zones
```

La `Description` de l'AuditLog est **auto-générée en C#** :
- `$"Projet supprimé: {p.Nom} · {resources.Count} fichier(s)"`
- `$"Zone supprimée: {nomZone} · {resCount} fichier(s)"`
- `$"OLT supprimé: {o.Nom}"`, etc.

**La saisie utilisateur est collectée mais jamais persistée** — c'est un gap fonctionnel à combler.

### Redirect sans filtre

Après suppression → `RedirectToAction(nameof(Index))` sans conserver les filtres de recherche.

### Transaction sécurisée (Projets/Zones)

Pour les entités avec ressources : `ExecutionStrategy` + transaction explicite. La suppression physique des fichiers se fait APRÈS le `SaveChanges()` réussi.

---

## 9. DatabaseInitializer — Alternative aux Migrations EF

**Fichier :** `Infrastructure/Data/DatabaseInitializer.cs`

Au lieu d'utiliser les migrations EF Core, le schéma est géré via des **commandes SQL brutes idempotentes** exécutées au démarrage (`Program.cs` → `DatabaseInitializer.InitializeAsync(db)`).

### Stratégie

1. `db.Database.EnsureCreated()` crée le schéma initial depuis les entités EF
2. `DatabaseInitializer` applique des **ALTER TABLE** conditionnels (`IF NOT EXISTS`) pour :

| Méthode | Action |
|---------|--------|
| `AddClientContactColumns()` | Ajoute Representateur, Tel, Email aux Clients |
| `AddIsTrackedColumns()` | Ajoute `IsTracked` bit sur Olts (DEFAULT 0), Fdts/Fats/Bpis/BoitiersEtage (DEFAULT 1) |
| `AddResourceMetadataColumns()` | Ajoute UploadedByUserId, UploadedAt, FileSize, FileExtension, ContentType |
| `CreateDeletionRequestsTable()` | Crée la table DeletionRequests avec FK et index |
| `AddProjetProgression()` | Ajoute Progression decimal(5,2) aux Projets |
| `AddZoneProgression()` | Ajoute Progression decimal(5,2) aux Zones |
| `CreateTodoListeProjetTable()` | Crée table avec FK CASCADE sur ProjetId |
| `CreateTodoListeZoneTable()` | Crée table avec FK CASCADE sur ZoneId + index composites |

### Avantages de cette approche
- Pas de dossier Migrations à maintenir
- Chaque ajout est idempotent (safe à relancer)
- Schéma initial propre via EF + évolutions via SQL contrôlé
- Adapté à un déploiement monoposte sans processus de migration complexe

### Cas spécial Phase A — Table Fibres (Program.cs)

Lors de l'ajout du nouveau schéma Fibre (suppression Source/Cible, ajout Indice/Label/IsTracked), `EnsureCreated()` ne pouvant pas modifier une table existante ni recréer une table manquante sur une DB déjà existante, la gestion du schéma Fibres est faite directement dans `Program.cs` (avant `EnsureCreated()`) :

```csharp
// 1. DROP si ancien schéma détecté (idempotent)
IF EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Fibres' AND COLUMN_NAME='SourceEquipementType')
    DROP TABLE Fibres

// 2. CREATE si manquante (couvre DB existante après DROP ou première install)
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='Fibres')
    CREATE TABLE [Fibres] (...) + index ZoneId + UNIQUE (ZoneId, TypeFibre, Indice)
```

**Règle générale établie :** Pour tout nouveau schéma incompatible avec `EnsureCreated`, utiliser ce pattern DROP conditionnel + CREATE TABLE idempotent dans `Program.cs`, jamais d'ALTER TABLE.

---

## 10. Convention AuditLog

Le champ `AuditLog.Description` (Required, max 2000 chars) est **auto-généré en C#** pour chaque action :

- **Create** : `"Projet créé: {Nom}"`
- **Update** : `"Projet modifié: {Nom}"`
- **Delete** : `"Projet supprimé: {Nom} · {N} fichier(s)"`
- **DeleteWithFiles** : ActionType distinct pour tracer les suppressions avec fichiers associés

**Important :** La Description ne contient PAS la raison saisie par l'utilisateur lors du prompt de suppression (voir section 8 — gap fonctionnel).

Le `AuditLog` inclut un **snapshot technicien** (`NomTech`, `PrenomTech`) pour conserver l'identité même si le compte utilisateur est supprimé (FK SetNull).

---

## 11. Gestion de Fichiers

- **Upload temporaire** : `/uploads/temp/{sessionGuid}/` (max 20 fichiers, 200 Mo)
- **Stockage final** : `/uploads/projets/{projetId}/` ou `.../zones/{zoneId}/`
- **Suppression** : Workflow `DeletionRequest` → approbation superviseur → suppression physique
- **Types autorisés** : images, PDF, Word, PowerPoint, Excel, DWG (CAD)
- **Taille max** : 50 Mo par fichier

---

## 12. Module Sécurité

- **Alertes réseau** : 3 niveaux (Info/Warning/Critical)
- **Détection OLTs malveillants** : Entité `MaliciousOlt` + vue dédiée
- **Simulations d'attaque** : Niveaux de risque (Faible/Moyen/Élevé/Critique)
- **Captures trafic** : Enregistrement snapshots réseau
- **Événements sécurité** : Journalisation SecurityEvent

---

## 13. Frontend — Design System Télécom

**Thème "NOC v3"** avec variables CSS :
```css
--color-telecom-blue: #1e3a8a    /* Primaire */
--color-fiber-orange: #ea580c    /* Accent */
--color-status-online: #10b981   /* Succès */
--color-status-offline: #ef4444  /* Danger */
--color-status-warning: #f59e0b  /* Avertissement */
```

**Composants UI :** Topbar + Sidebar collapsible + Modales AJAX hybrides + Tables filtrables + Badges statut + Barres de progression + Dark mode (localStorage)

**JavaScript :**
- `gpon-fileui.js` — Système d'upload drag-and-drop avec modes temp/ajax
- `gpon-architecture-filters.js` — Filtrage de l'arbre d'architecture GPON

---

## 14. Mode Kiosk

- Lancement automatique de Edge en plein écran
- Profil isolé dans `%TEMP%\SmartGPON_Kiosk`
- Gestion des processus zombies (nettoyage PowerShell)
- Bouton d'arrêt dans la topbar (ShutdownController)
- Conçu pour terminaux terrain dédiés

---

## 15. Données de Test (Seed)

**4 utilisateurs :**
- `admin@smartgpon.local` / `Admin@123456` — Superviseur
- `chef@smartgpon.local` / `Chef@123456` — Membre + ChefProjet
- `dessin@smartgpon.local` / `Dessin@123456` — Membre + TechDessin
- `visiteur@smartgpon.local` / `Visit@123456` — Visiteur

**Données métier :** 3 clients (Algérie Télécom, Mobilis, Djezzy Fibre), 3 projets, 5 zones, 4 OLTs, 5 FDTs, 5 FATs, 5 BPIs avec affectations RBAC.

---

## 16. Phase A — Interface Fibres Optiques (implémentée)

### Objectif

Ajouter une interface CRUD complète pour les **Lignes Fibre Optique** dans le modèle "stock zone" : chaque fibre appartient directement à une Zone, avec nommage automatique `{coreCount}/{indice}` (ex: `"144/1"`, `"24/3"`).

### Fichiers modifiés / créés

| Fichier | Action | Détail |
|---------|--------|--------|
| `Core/Entities/GponEntities.cs` | Modifié | Nouvelle entité Fibre (suppression Source/Cible, ajout Indice/Label/IsTracked) |
| `Infrastructure/Data/ApplicationDbContext.cs` | Modifié | Config EF : suppression conversions Source/Cible, ajout index UNIQUE (ZoneId, TypeFibre, Indice) |
| `Program.cs` | Modifié | DROP conditionnel + CREATE TABLE Fibres avant EnsureCreated |
| `ViewModels/ViewModels.cs` | Modifié | 3 VMs remplacés — FibreCreateVM (sans Nom), FibreUpdateVM, FibreDisplayVM |
| `Controllers/RbacControllerBase.cs` | Modifié | Ajout `ProjetIdFromFibreAsync()` (symétrie architecturale) |
| `Controllers/FibresController.cs` | Créé | CRUD complet : Index, GET/POST Create, GET/POST Edit, POST Delete |
| `Views/Fibres/Index.cshtml` | Créé | Vue AJAX Modal Hybride (pattern OLTs) |
| `Infrastructure/Services/ProgressionService.cs` | Modifié | Fibres ajoutées dans `SyncTodoZone` |
| `Controllers/TodoController.cs` | Modifié | Fibres chargées dans `GetTodoZone` + tri custom (Fibre en dernier) |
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

## 17. Points d'Attention / Axes d'Amélioration

| Catégorie | Constat |
|-----------|---------|
| **Tests** | Aucun test unitaire ni d'intégration (pas de projet .Tests) |
| **CI/CD** | Aucun pipeline (pas de Dockerfile, pas de GitHub Actions) |
| **Migrations** | Pas d'EF Migrations — schéma via `EnsureCreated` + `DatabaseInitializer` SQL idempotent |
| **i18n** | Interface en français uniquement, textes hardcodés |
| **HTTPS** | Serveur en HTTP uniquement (localhost:5000) |
| **API REST** | Pas d'API séparée — MVC server-rendered + endpoints AJAX modaux |
| **Scalabilité** | SQL Server local, pas de cache distribué, session en mémoire |
| **Sécurité auth** | Mots de passe de seed faibles, pas de 2FA |
| **Documentation** | Bonne documentation interne (3 fichiers .md de référence) |

---

## Résumé

SmartGPON est une application **monolithique MVC robuste et fonctionnelle** pour la gestion de déploiements FTTH/GPON. Elle couvre l'ensemble du cycle de vie : de la planification des projets à l'installation terrain, avec :

- **Architecture AJAX Modal hybride** (P24) pour un UX fluide sans rechargement de page
- **Suppression à deux niveaux** : listener global `_Layout` (toutes entités) + DELETEGUARD spécialisé (Zones), avec un gap sur la persistance de la raison utilisateur
- **DatabaseInitializer + Program.cs** comme alternative pragmatique aux migrations EF Core (pattern DROP conditionnel + CREATE TABLE idempotent)
- **Système de progression REV4** "Cascade Absolu" automatisé — 6 types d'équipements trackés (OLT, FDT, FAT, BPI, BoitierEtage, Fibre)
- **RBAC granulaire** à 3 niveaux (rôles Identity + affectations projet)
- **Audit immuable** avec snapshots technicien et descriptions auto-générées (raison utilisateur non persistée — gap identifié)
- **Module sécurité** avec simulations d'attaque et détection OLTs malveillants
- **Phase A (Fibres)** — Interface CRUD stock zone avec auto-naming, IsTracked, intégration TodoListe

L'application est optimisée pour un déploiement en mode kiosk sur des postes terrain dans un contexte télécom algérien.
