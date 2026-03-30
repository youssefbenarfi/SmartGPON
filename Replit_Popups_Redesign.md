# SmartGPON — Redesign ciblé des Popups (Gérer Affectations & Détails)

> **Contexte :** Ce document est un prompt destiné à recoder **uniquement** le design de deux interfaces modales spécifiques de la page Affections (`Index.cshtml`), générées dynamiquement en JavaScript.

---

## 1. LE THÈME DE L'APPLICATION (À utiliser strictement)

```css
:root {
  --color-telecom-blue:       #1e3a8a;   /* Bleu principal (primaire) */
  --color-telecom-blue-bg:    #93c5fd;   /* Bleu clair fond */
  --color-steel:              #64748b;   /* Gris texte secondaire / icônes */
  --color-steel-light:        #f8fafc;   /* Fond gris très clair (body) */
  --color-steel-border:       #e2e8f0;   /* Bordures */
  
  --color-status-online:      #10b981;   /* Vert succès/actif */
  --color-status-offline:     #ef4444;   /* Rouge erreur/danger */
  --color-status-warning:     #f59e0b;   /* Ambre/Orange */
  
  --color-bg-base:    #f8fafc;
  --color-bg-surface: #ffffff;   /* Fond blanc pour cartes/modals */
  --color-text-main:  #0f172a;   /* Texte principal foncé */
  --color-text-muted: #64748b;   /* Texte grisé/secondaire */
  --color-border:     #e2e8f0;   /* Bordures de base */
}

/* Classes utilitaires disponibles via le CSS global : */
/* Boutons : .sg-btn, .sg-btn-primary, .sg-btn-outline, .sg-btn-danger */
/* Badges : .badge-status, .badge-status.status-online, .status-warning, .status-info, .status-offline */
/* Typos Bootstrap & Custom dispo : .fw-500, .fw-600, .fw-700, .text-muted, .small */
```

---

## 2. OBJECTIF DU REDESIGN

Je souhaite moderniser et rendre très "premium" l'affichage (HTML/CSS) généré à l'intérieur de ces deux fonctions JavaScript. Le code HTML est actuellement injecté sous forme de chaînes de caractères (`innerHTML`).

**Tu dois uniquement me fournir la nouvelle implémentation de ces deux fonctions JS** en gardant la logique fonctionnelle AJAX, les balises `<form>`, les `name="..."` sur les inputs, et la logique du carrousel intactes, mais avec un HTML beaucoup plus élégant et structuré. Un passage à des template literals (backticks ` `` `) au lieu des concaténations avec des `+` serait beaucoup plus propre.

---

## 3. POPUP 1 : GÉRER LES AFFECTATIONS (`openUserAssignmentsPopup`)

**Composants à redesigner dans le HTML généré :**
1. **L'en-tête dynamique** : Affichage du nom prenom enrichi et du badge Poste (le set dans `modal-title`).
2. **La section "Ajouter une affectation"** (`ProjetId`, zone `zones-many-container`, bouton `submit`). Actuellement tout est tassé. Il faut :
   - Un vrai espacement.
   - Un encart visuel distinct (ex: fond très léger, bordure arrondie) avec un titre élégant au lieu de `── Ajouter... ──`.
   - Les `checkboxes` de zones : un style customisé ou au moins des labels plus propres avec hover states limités par `--color-border`.
3. **La section "Affectations existantes"** (Le carrousel) :
   - Remplacer le badge projet (actuellement pleine largeur) par un en-tête de carte "premium".
   - Le tableau intérieur `sg-table` : plus aéré, une vraie icône poubelle design au lieu du gros bouton par défaut.
   - Les contrôles du carrousel (`< 1 / 2 >`) : en faire des petites "pilules" de pagination centrées ou alignées proprement plutôt qu'un gros bloc massif.

---

## 4. POPUP 2 : DÉTAILS PROFIL (`openDetailsPopup`)

**Composants à redesigner dans le HTML généré :**
1. **En-tête du profil (Hero banner miniature)** :
   - L'avatar rond avec initiale : l'agrandir un peu, ajouter une ombre légère, peut-être un anneau autour.
   - La dispo du nom, email, rôles (Identity Role vs Poste technique).
2. **Métadonnées** : Présenter la "Spécialité" et "Rôle Identity" sous forme de petites cartes infos (tags) plutôt qu'une liste de définition `dl/dt/dd` vieillotte.
3. **Zone des affectations (Lecture seule)** :
   - Conserver le code de logique du carrousel (`detail-carousel-...`).
   - S'inspirer fortement du design défini pour le Popup 1, mais sans aucun bouton d'action.

---

### Instructions Strictes :
- **Ne touche pas** à la fonction `async` et au chemin des URL `fetch('@Url.Action(...)')`.
- **Ne casse pas** l'attribut `name="ProjetId"` ou les `id="..."` utilisés par les `onchange`.
- **Ne change pas** le nom des fonctions appelées : `onProjetManyChanged()`, `deleteAssignment()`, `toggleAllZones()`, `handleCarouselMove()`.
- L'objectif est 100% sur le **Design UI/UX (Aesthetics)** et le passage du code d'injection HTML en **Template Literals (mots-clé `${var}`)**.  
