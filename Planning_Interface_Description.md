# SmartGPON — Description Complète : Interface "Planning IA" (Supervision de Zone)
# Version 2 — Mise à jour avec corrections sécurité, robustesse et exigences visuelles

---

## PARTIE 1 — BLOCS, BOUTONS ET FILTRES DE L'INTERFACE

---

### BLOC 0 — EN-TÊTE DE PAGE

**Breadcrumb :**
> Accueil > Planning IA

**Titre H1 :**
> 📊 Supervision & Planning de Zone

---

### BLOC 1 — BARRE DE SÉLECTION (Filtres contextuels)

Barre horizontale en haut de page (sg-card, flex row).

| Contrôle | Type | Comportement |
|----------|------|-------------|
| **Projet** | `<select id="sel-projet">` | Liste tous les projets. Au changement → charge les zones via AJAX `GetZonesByProjet` |
| **Zone** | `<select id="sel-zone">` | Liste les zones du projet sélectionné. Au changement → `loadZoneCore()` puis `loadZoneAnalytics()` en différé |
| **Bouton "Charger"** | `btn sg-btn-primary` | Force le rechargement. Icône `bi-arrow-clockwise` |

**Comportement AJAX — 2 appels séparés (Fix #8 — Performance) :**

**Appel 1 — Immédiat** : GET `/Planning/LoadZoneCore?projetId=X&zoneId=Y`
→ `{planningId, versionToken, ganttBlocs, description, entites, dateDebut, dateFin, todoTaches, lastIaCallAt}`

**Appel 2 — Lazy (150ms après affichage)** : GET `/Planning/LoadZoneAnalytics?planningId=Z`
→ `{gaussJson, perteJson, markovJson, iaAnalyseJson}`

> **Fix #6 — Dates invalides** : Si `dateDebut` ou `dateFin` est null ou `dateFin <= dateDebut`, le backend retourne une erreur et l'UI affiche :
> `"📅 Dates du projet non configurées — [Configurer le projet →]"`

---

### BLOC 2 — ZONE PRINCIPALE (Layout 2 colonnes)

```
┌──────────────────┬─────────────────────────────────────────────────────┐
│   COL GAUCHE     │              COL DROITE                             │
│   (25% largeur)  │              (75% largeur)                          │
│                  │                                                     │
│   [BLOC 2A]      │              [BLOC 2B]                              │
│   Todo Liste     │              Diagramme de Gantt SVG                 │
│                  │                                                     │
└──────────────────┴─────────────────────────────────────────────────────┘
```

---

#### BLOC 2A — TODO LISTE (Colonne gauche)

**En-tête** : Titre "Tâches de la zone" + compteur `(X/Y complètes)` en badge

**Liste des tâches** (read-only, chargées depuis la BDD) :

Chaque item affiche :
- Icône de statut :
  - `bi-circle` gris → NonFait
  - `bi-arrow-repeat` bleu → EnCours
  - `bi-check-circle-fill` vert → Terminé
- Texte de la tâche
- Badge de priorité (si disponible)

**Barre de progression globale** en bas de la colonne :
- Barre visuelle : % de tâches Terminées
- Texte : `"X% complété"`

**Bouton** : `[Voir todo complète →]` → lien vers la vue Todo existante (nouvel onglet)

---

#### BLOC 2B — DIAGRAMME DE GANTT SVG (Colonne droite)

**En-tête du Gantt** :
- Label "Planification des entités" à gauche
- **Bouton `[⚡ Auto-Gantt]`** → `autoGantt()`. Icône `bi-lightning-fill`, style `sg-btn-outline`
- **Bouton `[💾 Sauvegarder Gantt]`** → POST `/Planning/SaveGantt`. Icône `bi-floppy`, style `sg-btn-primary`

> **Fix #5 — Confirmation obligatoire** : Si des blocs existent déjà, Auto-Gantt affiche `confirm("⚠️ Cette action remplace le Gantt actuel. Continuer ?")` avant d'exécuter.

**Corps du SVG :**

```
      | Jan  | Fév  | Mar  | Avr  | Mai  |
──────┼──────┼──────┼──────┼──────┼──────┤
 OLT  │██████│      │      │      │      │
──────┼──────┼──────┼──────┼──────┼──────┤
Fibre │      │██████│██████│      │      │
──────┼──────┼──────┼──────┼──────┼──────┤
 FDT  │      │██████│██████│      │      │ ← en parallèle avec Fibre
──────┼──────┼──────┼──────┼──────┼──────┤
 FAT  │      │      │      │██████│      │
──────┼──────┼──────┼──────┼──────┼──────┤
 BPI  │      │      │      │      │██████│
──────┼──────┼──────┼──────┼──────┼──────┤
 BEt  │      │      │      │      │  ████│
```

**Axe Y** : OLT, Fibre, FDT, FAT, BPI, Boîtier d'Étage *(uniquement les entités existantes dans la zone)*
**Axe X** : Timeline `dateDebut` → `dateFin`, en semaines ou mois

**Hauteurs dynamiques SVG** :
- Hauteur de ligne : **52px fixe** par entité — jamais compressée
- Hauteur totale SVG = `nb_entités × 52 + 60px`
- Valide de 1 à 6 entités sans chevauchement ni compression

**Interactions SVG — Mode Manuel :**
- **Créer** : clic + glisser horizontal → rectangle preview bleu → bloc créé
- **Redimensionner** : tirer les bords gauche/droite du bloc
- **Déplacer** : glisser le bloc horizontalement
- **Supprimer** : clic droit → menu `[Supprimer]`
- **Tooltip survol** : `"Entité du X au Y (N jours)"`

**Ligne "aujourd'hui"** : trait vertical rouge pointillé

**Légende** : 🟦 Planifié  🟩 Complété  🟥 En retard

> **Fix #4 — Conflit multi-utilisateurs** : Chaque sauvegarde vérifie le `VersionToken`. En cas de conflit (HTTP 409) : `"⚠️ Planning modifié par quelqu'un d'autre. [Écraser] [Recharger]"`

---

### BLOC 3 — ZONE DE DESCRIPTION TERRAIN

**En-tête** : "📝 Description des conditions terrain"

**`<textarea id="description-terrain">`** :
- Hauteur : 150px
- Placeholder : *"Décrivez les conditions de travail : type de sol, accès difficile, météo, équipe disponible, risques potentiels, facteurs favorables..."*
- Sauvegarde auto : debounce 1,5s → POST `/Planning/SaveDescription`

**Indicateur de sauvegarde** :
- `💾 Sauvegardé` (vert) — après sauvegarde réussie
- `⏳ Enregistrement...` (gris) — pendant le POST
- `⚠️ Non sauvegardé` (orange) — modification non sauvegardée
- `⚠️ Session expirée — Reconnectez-vous` (rouge) — si le POST retourne **401**

> **Fix #9 — Session expirée pendant autosave** : Si le POST `/SaveDescription` retourne 401, l'indicateur passe en rouge avec le message d'alerte. Le contenu de la description est **automatiquement sauvegardé dans `localStorage`** comme backup temporaire, afin qu'il soit restauré à la reconnexion. L'utilisateur ne perd aucune donnée.

---

### BLOC 4 — BARRE D'ANALYSE ET DIAGRAMMES

#### Bouton 1 — `[🤖 Analyser avec IA]`
- Style : `sg-btn-primary`
- Action : POST `/Planning/CallIa` — envoie `{planningId, ganttBlocsActuels, description}` directement *(Fix #3 — pas de lecture en BDD)*

> **Fix #2 — Cooldown 5 min** : Si `LastIaCallAt < 5 min`, bouton désactivé avec countdown : `"Disponible dans 3:42"`

> **Fix #3 — Cohérence** : Les blocs Gantt sont lus depuis le SVG DOM et envoyés directement dans le POST — pas depuis la BDD. Pas besoin de sauvegarder d'abord.

**Badge résultat IA** (après appel) :
- Score `0-3` → vert, `4-6` → orange, `7-10` → rouge
- `"Dernier appel IA : il y a X min"`

#### Bouton 2 — `[📊 Diagramme de Gauss]`
- Style : `sg-btn-outline`
- Désactivé si non calculé

> **Fix #7 — Explication** : `title="Lancez d'abord l'analyse IA pour calculer ce diagramme"` + texte sous les boutons : `"ⓘ Cliquez sur Analyser avec IA pour activer les diagrammes"`

#### Bouton 3 — `[📉 Diagramme de Perte]`
- Style : `sg-btn-outline`

#### Bouton 4 — `[🔗 Chaîne de Markov]`
- Style : `sg-btn-outline`

---

## PARTIE 2 — LES 3 POPUPS ANALYTIQUES (Exigences Visuelles NON NÉGOCIABLES)

> **Règles communes à tous les popups :**
> - `min-width: 700px`, `max-width: 900px`
> - `max-height: 90vh` + `overflow-y: auto`
> - Padding interne : `24px`
> - Titre : `font-size: 18px`, icône + texte, `border-bottom: 1px`
> - Sections séparées par `margin: 20px 0`
> - Chart.js : **toujours** `maintainAspectRatio: false` + conteneur hauteur fixe
> - Aucun texte coupé : `overflow: hidden` + `text-overflow: ellipsis` + `title=` natif
> - Responsive `< 768px` : passage en colonne
> - **Tester valeurs extrêmes** : μ=5j, μ=500j, σ=0, Markov un état à 100%, 1 et 6 entités

---

### POPUP 1 — DIAGRAMME DE GAUSS

**Titre** : `📊 Distribution probabiliste de complétion`

**Section 1 — Cartes paramètres** : grille **3 colonnes égales**
- Valeur : `font-weight: bold`, `font-size: 20px`
- Label : `font-size: 12px`, couleur grise

| μ = X jours | σ = X jours | P(fin dans les temps) = X% |

**Section 2 — Graphique Chart.js** :
- Canvas `min-height: 320px`, padding `40px` tous côtés
- Axe X : labels espacés, unité "jours", rotation si > 10 points seulement
- Axe Y : `0` à `1`, format `0.00` max
- Zones colorées σ vert et 2σ bleu : `opacity: 0.15 à 0.20` — jamais masquer la courbe
- Ligne μ (verte) et dateFin (rouge) : labels flottants **au-dessus** de l'axe X, jamais superposés à la courbe
- Légende en **haut**, `font-size: 13px` minimum
- Tooltip : `"Durée : X jours — Probabilité : Y%"`

**Section 3 — Interprétation IA** (si disponible) :
> *"Avec un risque score de 6/10, il y a 72% de chance de terminer dans les délais."*

---

### POPUP 2 — DIAGRAMME DE PERTE

**Titre** : `📉 Courbe de perte / risque de dépassement`

**Section 1 — Résumé risque** : grille **3 colonnes** (cohérence avec Gauss)

| Probabilité de retard | Dépassement probable | Dépassement critique (5%) |

**Section 2 — Graphique Chart.js** :
- Canvas `min-height: 320px`, padding `40px`
- Axe X : `0` à `60` jours, **aucune valeur négative**
- Axe Y : `0%` à `100%`, axe **gauche**
- Courbe lisse : `tension: 0.4` minimum
- Ligne référence verte (0%) et rouge (risque actuel) : `borderDash` pour distinguer des courbes
- Tooltip : `"Probabilité de dépasser de X jours ou plus : Y%"`

**Section 3 — Facteurs de risque** :
- Icônes ❌ / ✅, `font-size: 14px`, `line-height: 1.8`, `padding-bottom: 8px` par item
- Chaque facteur sur **sa propre ligne** — aucune liste serrée

---

### POPUP 3 — CHAÎNE DE MARKOV

**Titre** : `🔗 Modélisation Chaîne de Markov — États du projet`

**Section 1 — Badge état actuel** :
- `padding: 12px 24px`, `font-size: 18px`, `border-radius: 8px`
- Couleurs : NonCommencé=gris, EnCours=bleu, AtRisque=orange, Bloqué=rouge, Terminé=vert

**Section 2 — Matrice 5×5** :
- Bordures visibles, header fond `#f0f4f8`
- Cellules : `padding: 10px 16px`, valeurs centrées, `table-layout: auto`
- Coloration selon valeur : `< 20%` gris clair, `20-60%` orange clair, `> 60%` vert/bleu clair — `opacity: 0.2`

**Section 3 — Prédictions** : grille **3 colonnes**
- T+7j, T+30j, T=fin — chaque carte avec barre de progression interne colorée selon l'état probable

**Section 4 — Graphique barres empilées** :
- `min-height: 250px`
- Légende en **bas** — jamais superposée
- Couleurs cohérentes avec les badges d'état

---

## PARTIE 3 — SÉCURITÉ PAR RÔLE (Côté serveur — Fix #1)

> **CRITIQUE** : Les permissions sont vérifiées **côté serveur** via `[Authorize(Roles)]` — pas seulement masquées dans l'UI.

| Action | Rôles autorisés (serveur) |
|--------|--------------------------|
| Voir l'interface | Tous |
| Modifier le Gantt (`SaveGantt`) | Superviseur, Chef |
| Écrire la description (`SaveDescription`) | Superviseur, Chef, TechTerrain, TechDessin |
| Appeler l'IA (`CallIa`) | Superviseur, Chef |
| Voir les diagrammes (`LoadZoneAnalytics`) | Tous |

---

## PARTIE 4 — FLUX UTILISATEUR COMPLET

```
1. Choisir Projet → Choisir Zone
         ↓
2. LoadZoneCore (immédiat) → Gantt + Todo + Description
   + LoadZoneAnalytics (150ms après) → 3 Diagrammes
         ↓
3. [Option A] Modifier Gantt manuellement → Sauvegarder (+ VersionToken)
   [Option B] Auto-Gantt (confirmation) → Sauvegarde auto
         ↓
4. [Optionnel] Écrire description terrain (autosave 1,5s — backup localStorage si 401)
         ↓
5. [🤖 Analyser avec IA] (cooldown 5 min)
   → Gemini reçoit ganttBlocsActuels + description directement
   → Retourne {risqueScore, facteurs, delaiAjuste}
   → Recalcule et sauvegarde Gauss + Perte + Markov
         ↓
6. Ouvrir chaque popup pour analyser
```

---

## PARTIE 5 — DONNÉES NÉCESSAIRES DE LA BDD

- `Projet.DateDebut` + `Projet.DateFin` *(validés non null et cohérents)*
- Entités de la zone : `Olts`, `Fibres`, `Fdts`, `Fats`, `Bpis`, `BoitiersEtage`
- Tâches todo : `TodoListesZones` avec `TacheStatut`
- `PlanningZone` (GanttJson, Description, GaussJson, PerteJson, MarkovJson, IaAnalyseJson, LastIaCallAt, VersionToken)
