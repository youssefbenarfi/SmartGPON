# SmartGPON — Redesign de l'interface « Gestion des Affectations »

> **Contexte :** Ce document décrit en détail l'interface Affectations de l'application SmartGPON (ASP.NET Core / Razor / Bootstrap 5 / vanilla JS). Il inclut le thème exact de l'application, la description fonctionnelle complète, et les instructions précises pour générer un design moderne, cohérent et professionnel **uniquement pour cette page**.

---

## 1. THÈME GLOBAL DE L'APPLICATION (à respecter strictement)

### 1.1 Palette de couleurs (CSS custom properties)

```css
:root {
  /* Couleurs principales */
  --color-telecom-blue:       #1e3a8a;   /* Bleu principal — boutons primaires, accents, sidebar active */
  --color-telecom-blue-dark:  #1e293b;   /* Fond sombre profond */
  --color-telecom-blue-bg:    #93c5fd;   /* Bleu clair (background léger) */
  --color-telecom-blue-hover: #1d4ed8;   /* Hover sur boutons primaires */
  --color-steel:              #64748b;   /* Gris acier — textes secondaires, icônes */
  --color-steel-light:        #f8fafc;   /* Fond très clair */
  --color-steel-border:       #e2e8f0;   /* Bordures */
  --color-steel-dark:         #334155;   /* Gris sombre */
  --color-fiber-orange:       #ea580c;   /* Orange — alertes, notifications, danger secondaire */

  /* Statuts réseau */
  --color-status-online:      #10b981;   /* Vert — actif, en cours, succès */
  --color-status-offline:     #ef4444;   /* Rouge — erreur, suppression, inactif */
  --color-status-warning:     #f59e0b;   /* Ambre — avertissement, suspendu */
  --color-status-maintenance: #6b7280;   /* Gris — maintenance, lecture seule */

  /* Surfaces */
  --color-bg-base:    #f8fafc;   /* Fond de page général */
  --color-bg-surface: #ffffff;   /* Fond des cards, modals, sidebar */
  --color-text-main:  #0f172a;   /* Texte principal */
  --color-text-muted: #64748b;   /* Texte secondaire / grisé */
  --color-border:     #e2e8f0;   /* Bordures légères */

  /* Typographie */
  --font-sans: 'Inter', system-ui, sans-serif;

  /* Layout */
  --sidebar-w:           260px;
  --sidebar-collapsed-w: 64px;
  --topbar-h:            60px;
}

/* Mode sombre (classe .dark sur body) */
.dark {
  --color-bg-base:    #0f172a;
  --color-bg-surface: #1e293b;
  --color-text-main:  #f8fafc;
  --color-text-muted: #94a3b8;
  --color-border:     #334155;
  --color-telecom-blue: #3b82f6;
  --color-steel-border: #334155;
}
```

### 1.2 Composants de base

**Police :** Google Fonts — `Inter` (400, 500, 600, 700). Taille de base : `13.5px`.

**Cards (`sg-card`) :**
```css
background: var(--color-bg-surface);
border: 1px solid var(--color-border);
border-radius: 4px;
padding: 20px;
box-shadow: 0 1px 2px rgba(15,23,42,0.05);
```

**Tables (`sg-table`) :**
- En-têtes : `font-size:10.5px; letter-spacing:0.12em; text-transform:uppercase; color: var(--color-text-muted); font-weight:700;`
- Bordure inférieure sur chaque ligne : `1px solid var(--color-border)`
- Hover ligne : `background: rgba(100,116,139,0.05)`

**Boutons :**
| Classe | Style |
|--------|-------|
| `.sg-btn.sg-btn-primary` | `background:#1e3a8a; color:#fff; font-weight:500; border-radius:4px; padding:6px 14px;` |
| `.sg-btn.sg-btn-outline` | `background:#fff; border:1px solid #e2e8f0; color:#0f172a;` |
| `.sg-btn.sg-btn-danger`  | `background:#ef4444; color:#fff;` |

**Badges de statut (`badge-status`) :**
| Classe | Couleur |
|--------|---------|
| `.status-online`  | Fond `rgba(16,185,129,0.1)` + texte vert `#10b981` |
| `.status-offline` | Fond `rgba(239,68,68,0.1)` + texte rouge `#ef4444` |
| `.status-warning` | Fond `rgba(245,158,11,0.1)` + texte ambre `#f59e0b` |
| `.status-info`    | Fond `rgba(59,130,246,0.1)` + texte bleu `#3b82f6` |

**Modals overlay :**
- Fond : `rgba(0,0,0,0.5)` fixed, pleine page, `z-index:9999`
- Boîte : `background:#fff; border-radius:8px; box-shadow:0 10px 30px rgba(0,0,0,0.2); max-height:90vh; overflow-y:auto`
- Animation d'entrée : `translateY(-20px) → (0)` + `opacity 0 → 1` en `0.2s ease`

**Toasts (notifications flash) :**
- Position : `fixed; bottom:24px; right:24px`
- `border-left: 4px solid` (vert=succès, rouge=erreur)
- Auto-dismiss après 3,5s avec fade-out

---

## 2. LAYOUT GÉNÉRAL DE LA PAGE (contexte)

La page s'inscrit dans un layout deux colonnes :
- **Sidebar gauche** fixe (260px, réduit à 64px si collapsed), fond blanc, sections de navigation groupées par catégorie
- **Topbar** fixe (60px hauteur), fond blanc, avec : bouton toggle sidebar | logo SmartGPON | badge env "NOC v3" | bouton rafraîchir | bouton shutdown | bouton thème clair/sombre | cloche notifications | menu utilisateur dropdown
- **Zone principale (`#main`)** : margin-left=260px, fond `#f8fafc`, contenu scrollable

La page affectations = `#main` uniquement. Ne pas recréer le layout global.

---

## 3. DESCRIPTION FONCTIONNELLE COMPLÈTE DE LA PAGE AFFECTATIONS

### 3.1 En-tête de page (`page-header`)

**Élément :** Conteneur flex avec deux zones côte à côte (justify-content: space-between).

**Zone gauche :**
- Breadcrumb : `Accueil > Affectations` (lien vers Home)
- Titre H1 : icône `bi-people-fill` + texte **"Gestion des affectations"**

**Zone droite (conditionnel) :**
- **Bouton "Nouvelle affectation"** — visible seulement si l'utilisateur N'est PAS technicien (`!Model.IsTech`)
  - Icône : `bi-link-45deg`
  - Style : `sg-btn sg-btn-primary`
  - Action : déclenche `openCreateModal()` → ouvre le **Modal Création** (voir §3.3)

---

### 3.2 Barre de filtres client-side (`sg-card mb-3`)

Card grise avec une rangée de contrôles de filtrage en temps réel (pas de rechargement de page) :

| Contrôle | ID | Comportement |
|----------|-----|-------------|
| Champ texte `search` | `srch-assign` | Filtre par nom/prénom (insensible à la casse, instant) |
| Sélecteur `<select>` | `filter-projet` | Filtre par nom de projet (liste générée dynamiquement) |
| Sélecteur `<select>` | `filter-zone` | Filtre par nom de zone (liste dynamique) |
| Sélecteur `<select>` | `filter-poste` | Filtre par poste : Chef / T.Terrain / T.Dessin (options fixes) |
| Bouton **"Réinitialiser"** | — | Réinitialise tous les 4 filtres → rappelle `filterTable()`. Icône `bi-x-circle` |

**Logique de filtrage JS :** Chaque ligne `<tr>` du tableau a les data-attributes `data-name`, `data-poste`, `data-projets`, `data-zones`. Le filtre masque les lignes ne correspondant pas (ET logique entre tous les filtres actifs).

**Clic sur badge dans le tableau → filtre rapide :** Les badges de poste, projet et zone dans le tableau sont cliquables (`onclick="applyFilter(...)"`) et appliquent directement le filtre correspondant.

---

### 3.3 Tableau principal (`sg-card` → `sg-table` id=`tbl-assignments`)

**Colonnes :**
| # | En-tête | Contenu |
|---|---------|---------|
| 1 | **Utilisateur** | Nom complet en `fw-500` |
| 2 | **Poste** | Badge-status cliquable (→ filtre). Couleurs : Chef=`status-warning`, T.Terrain/T.Dessin=`status-info` |
| 3 | **Spécialité** | Texte muted small ou `—` |
| 4 | **Projet(s)** | 1er projet affiché en badge `bg-light border` cliquable. Si >1 : affiche `+N` en tooltip listant les autres |
| 5 | **Zone(s)** | Même logique que Projet(s) |
| 6 | **Actions** | Groupe de boutons (120px de large) |

**Colonne Actions — 3 boutons max par ligne :**

| Bouton | Icône | Titre | Condition | Action |
|--------|-------|-------|-----------|--------|
| 👁️ **Voir profil** | `bi-eye` | "Détails profil" | Toujours visible | `openDetailsPopup(userId)` → Popup Détails lecture seule |
| 🔗 **Gérer affectations** | `bi-link-45deg` | "Gérer affectations" | Toujours visible | `openUserAssignmentsPopup(userId)` → Modal Affectations utilisateur |
| 🗑️ **Supprimer tout** | `bi-trash` | "Supprimer toutes les affectations" | Seulement si `row.CanManage` | `deleteAllUserAssignments(userId, name)` → confirm JS + boucle de suppression AJAX |

**État vide :** Si aucun utilisateur → ligne unique `colspan=6` : "Aucun utilisateur à afficher."

---

### 3.4 Modal Wrapper (pattern GPON, id=`sg-modal-overlay`)

Modal générique réutilisé pour plusieurs opérations. Structure fixe :
- **Header** : titre dynamique (`id="modal-title"`) + bouton ✕ `btn-close` → `closeModal()`
- **Body** : `<form id="sg-active-form">` — contenu injecté dynamiquement selon le contexte
- **Footer** : bouton "Annuler" (`closeModal()`) + bouton "Enregistrer" (`id="btn-modal-save"`, submit du form)

`closeModal()` vide le form, remet la largeur à 500px, masque l'overlay.

Le form écoute `submit` via un listener global qui intercepte, envoie en AJAX (POST + CSRF token), lit la réponse JSON. Cas :
- `{success:true}` → `closeModal()` + `location.reload()`
- `{pendingApproval:true}` → `alert(message)` + `closeModal()`
- `{errors:{...}}` → affichage inline de la validation par field

---

### 3.5 POPUP / MODAL 1 — "Nouvelle affectation" (`openCreateModal`)

**Déclencheur :** Bouton "Nouvelle affectation" (header, visible si !IsTech)

**Largeur modal :** 600px

**Contenu du form (template HTML `#template-create-assignment`) :**

1. **Sélecteur Utilisateur** (obligatoire `*`)
   - `<select name="UserId">` avec la liste de tous les utilisateurs assignables
   - Chaque `<option>` contient les data-attributes : `data-poste`, `data-specialite`, `data-postetype`
   - `onchange="autoFillUserInfo(this)"` → remplit automatiquement les 2 champs readonly ci-dessous

2. **Ligne 2 colonnes readonly (auto-rempli) :**
   - **Poste** : champ texte readonly (classe `display-poste`)
   - **Spécialité** : champ texte readonly (classe `display-specialite`)

3. **Sélecteur Projet** (obligatoire `*`)
   - `<select name="ProjetId">`
   - `onchange="onProjetChanged(this)"` → cascade vers le sélecteur Zone

4. **Sélecteur Zone** (optionnel)
   - `<select name="ZoneId">` dans `#zone-container` / `#zone-select`
   - Options rechargées dynamiquement selon le projet sélectionné (filtrage côté client depuis `zonesData` JSON)
   - Option par défaut : "— Tout le projet —" (valeur vide = affectation globale au projet)

**Validation inline :** Spans `field-validation-valid` sous UserId et ProjetId.

**Action du form :** POST `/Assignments/AssignmentCreate`

---

### 3.6 POPUP / MODAL 2 — "Affectations utilisateur" (`openUserAssignmentsPopup`)

**Déclencheur :** Bouton 🔗 sur chaque ligne du tableau

**Largeur modal :** 700px

**Titre dynamique :** Nom complet + badge-status du poste de l'utilisateur

**Bouton "Enregistrer" du footer :** masqué (remplacé par bouton "Ajouter" inline)

**Chargement AJAX :** GET `/Assignments/UserAssignmentsJson?userId=...` → JSON `{fullName, posteBadge, posteType, assignments:[...]}`

**Contenu généré dynamiquement (2 sections) :**

#### Section A — "Ajouter une affectation" (en haut)

Ligne flex avec 3 colonnes :
- **Col 1 (5/12)** : `<select name="ProjetId">` liste des projets
  - `onchange="onProjetManyChanged(this, isTech)"` → met à jour la zone B
- **Col 2 (5/12)** : Zone de sélection dynamique `#zones-many-container`
  - Si Chef : message statique "Chef : Projet complet via accès global" (pas de choix de zone)
  - Si Tech (Terrain/Dessin) : affiche `#zones-many-list` rechargé dynamiquement
    - Si projet sélectionné → liste de checkboxes des zones disponibles
    - Si >1 zone : checkbox "Toutes les zones" en tête (`onchange="toggleAllZones(this)"`) qui coche toutes et désactive les individuelles
    - Scrollable max-height:120px
- **Col 3 (2/12)** : Bouton **"Ajouter"** — submit du form (`w-100`)

**Action du form :** POST `/Assignments/AssignmentCreateMany`

#### Section B — "Affectations existantes" (en bas)

Les affectations existantes sont **regroupées par projet** et présentées dans un **carrousel** :

**Navigation carrousel :**
- Si >1 projet : barre avec ← / `< N / Total >` / → (boutons `btn-light border`)
- Si 1 seul projet : indicateur statique `< 1 / 1 >`

Pour chaque projet (slide du carrousel) :
- **Badge projet** : badge Bootstrap pleine largeur, `py-2 fs-6`, couleur selon statut :
  - En cours = `bg-success` (vert)
  - Terminé = `bg-primary` (bleu)
  - Suspendu = `bg-warning text-dark` (ambre)
- **Mini-tableau** des zones affectées :
  - Chaque ligne : icône `bi-geo-alt` + nom zone (ou "— (Membres globaux du projet)")
  - Si Superviseur/Chef : bouton 🗑️ `sg-btn-danger btn-sm` → `deleteAssignment(id)` (confirm + DELETE AJAX)

---

### 3.7 POPUP 3 — "Détails profil" (lecture seule, id=`details-popup`)

**Déclencheur :** Bouton 👁️ sur chaque ligne du tableau

**Type :** Popup distinct (pas le modal wrapper), fond `rgba(0,0,0,0.5)`, card 520px

**Chargement AJAX :** GET `/Users/UserDetails?id=...` → JSON

**Contenu :**

**En-tête profil :**
- Avatar circulaire (56×56px), fond `--color-telecom-blue`, initiales en blanc (2 premières lettres du nom)
- Nom complet (`fw-600 fs-5`) + email muted
- Badges : badge-status du poste + badge Actif/Inactif

**Liste de détails (`<dl class="row">`) :**
- Spécialité (si renseignée)
- Rôle Identity (Admin/Membre/Visiteur)

**Section Affectations actuelles (read-only, même carrousel que §3.6-B mais sans bouton suppression) :**
- Séparée par une bordure supérieure, titre "── Affectations Actuelles ──"
- Même logique de carrousel par projet (2 carrousels indépendants : `detail-carousel-*`)
- Sans bouton 🗑️ (lecture seule)
- Si aucune affectation : message "Aucune affectation." sur fond `#fafafa`

**Bouton fermeture :** `btn-close` Bootstrap en haut à droite → `closeDetailsPopup()`

---

### 3.8 Action "Supprimer toutes les affectations" (`deleteAllUserAssignments`)

**Déclencheur :** Bouton 🗑️ rouge sur ligne tableau (conditionnel `row.CanManage`)

**Flux :**
1. `confirm("Supprimer toutes les affectations de [nom] ?")` → annulable
2. GET `/Assignments/UserAssignmentsJson?userId=...` pour récupérer tous les IDs
3. Boucle `for...of` sur chaque affectation → POST `/Assignments/AssignmentDelete` avec CSRF token
4. `location.reload()` à la fin

---

### 3.9 Logique des rôles / permissions

| Rôle | Peut créer une affectation | Peut voir le popup détails | Peut gérer (ajouter/supprimer) | Peut supprimer tout |
|------|:-:|:-:|:-:|:-:|
| **Superviseur** | ✅ | ✅ | ✅ | ✅ (si `CanManage`) |
| **Chef** | ✅ | ✅ | ✅ (limité) | ✅ (si `CanManage`) |
| **Tech Terrain/Dessin** | ❌ (bouton masqué) | ✅ | ✅ | selon `CanManage` |
| **Visiteur** | ❌ (non visible) | — | — | — |

---

## 4. DONNÉES TECHNIQUES / APIs

| Endpoint | Méthode | Usage |
|----------|---------|-------|
| `GET /Assignments/UserAssignmentsJson?userId=` | GET | Charger affectations d'un user (JSON) |
| `POST /Assignments/AssignmentCreate` | POST+CSRF | Créer 1 affectation (form simple) |
| `POST /Assignments/AssignmentCreateMany` | POST+CSRF | Créer affectation avec multi-zones |
| `POST /Assignments/AssignmentDelete` | POST+CSRF | Supprimer 1 affectation par id |
| `GET /Users/UserDetails?id=` | GET | Profil complet d'un utilisateur (JSON) |

---

## 5. ICÔNES UTILISÉES (Bootstrap Icons 1.11)

| Icône | Usage |
|-------|-------|
| `bi-people-fill` | Titre de page + lien sidebar |
| `bi-link-45deg` | Bouton nouvelle affectation + bouton gérer |
| `bi-eye` | Bouton voir profil |
| `bi-trash` | Bouton supprimer |
| `bi-person` | Header popup détails |
| `bi-people` | Header modal affectations |
| `bi-geo-alt` | Icône de zone dans les listes |
| `bi-folder2-open` | Icône de projet dans les badges |
| `bi-chevron-left/right` | Navigation carrousel |
| `bi-x-circle` | Bouton réinitialiser filtres |
| `bi-arrow-repeat` | Loading spinner (texte) |

---

## 6. INSTRUCTIONS DE REDESIGN POUR REPLIT AI

### Objectif
Redesigner **uniquement** l'interface Affectations (`Views/Assignments/Index.cshtml`) avec un design moderne, premium, cohérent avec le thème de l'application décrit ci-dessus. Le résultat doit être **non-détectable comme généré par IA** : naturel, précis, professionnel.

### Contraintes à respecter absolument
1. **Conserver tous les IDs, noms de classes fonctionnels** (`srch-assign`, `filter-projet`, `tbl-assignments`, `sg-modal-overlay`, `details-popup`, etc.) — ils sont référencés par le JavaScript.
2. **Ne pas modifier la logique JavaScript** — seulement le HTML/CSS visuel.
3. **Utiliser les variables CSS de l'application** (`--color-telecom-blue`, `--color-bg-surface`, etc.) — ne pas hardcoder de couleurs.
4. **Bootstrap 5.3 est disponible** — utiliser ses classes utilitaires si besoin.
5. **Bootstrap Icons 1.11 est disponible** — utiliser les icônes `bi-*`.
6. **Police Inter est chargée** — obligatoire.
7. **Le mode sombre doit fonctionner** — les éléments doivent utiliser les variables CSS pour s'adapter automatiquement.

### Améliorations visuelles souhaitées
- Barre de filtres : style plus épuré, inputs avec focus ring bleu subtil
- Tableau : lignes plus aérées, avatar initiales à gauche du nom, hover plus visible
- Modals : header avec gradient subtil ou accent bleu sur la bordure supérieure
- Badges de poste : plus lisibles avec couleurs distinctes par rôle
- Boutons actions tableau : group de pilules compact, avec tooltip CSS natif
- Carrousel projets dans les popups : cards de projet plus claires, séparateur visuel
- Formulaire "Nouvelle affectation" : layout à 2 colonnes plus équilibré

### Ce qui ne doit PAS changer
- La structure sémantique du tableau (thead/tbody/tr/td)
- Les événements onclick sur tous les éléments interactifs
- Les `data-*` attributes sur les `<tr>`
- Le `<template id="template-create-assignment">` (contenu inchangé)
- Les `@Html.AntiForgeryToken()`, `@Url.Action(...)`, variables Razor
- La section `@section Scripts { <script>...</script> }`
