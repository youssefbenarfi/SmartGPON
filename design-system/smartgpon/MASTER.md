# Design System Master File

> **LOGIC:** When building a specific page, first check `design-system/pages/[page-name].md`.
> If that file exists, its rules **override** this Master file.
> If not, strictly follow the rules below.

---

**Project:** SmartGPON
**Generated:** 2026-04-04
**Category:** Telecom Network Management SaaS Dashboard (GPON/FTTH)

**Stack:** ASP.NET Core 8.0 MVC + Razor Views + Bootstrap 5.3.3 + Bootstrap Icons 1.11.3 + Vanilla JS ES6+ + Chart.js 4.4.4
**Language:** French (fr) — interface entière en français
**Auth:** Cookie-based, 8h sliding session — dark sidebar with role-based nav
**Icons:** Bootstrap Icons 1.11.3 (`<i class="bi bi-*">`) — do NOT use emojis

---

## Global Rules

### Color Palette

| Role | Hex | CSS Variable |
|------|-----|--------------|
| Primary | `#0F172A` | `--color-primary` |
| Secondary | `#1E293B` | `--color-secondary` |
| CTA/Accent | `#22C55E` | `--color-cta` |
| Background | `#020617` | `--color-background` |
| Text | `#F8FAFC` | `--color-text` |

**Color Notes:** Dark bg + green positive indicators

### Typography

- **Heading Font:** Plus Jakarta Sans
- **Body Font:** Plus Jakarta Sans
- **Mood:** friendly, modern, saas, clean, approachable, professional
- **Google Fonts:** [Plus Jakarta Sans + Plus Jakarta Sans](https://fonts.google.com/share?selection.family=Plus+Jakarta+Sans:wght@300;400;500;600;700)

**CSS Import:**
```css
@import url('https://fonts.googleapis.com/css2?family=Plus+Jakarta+Sans:wght@300;400;500;600;700&display=swap');
```

### Spacing Variables

| Token | Value | Usage |
|-------|-------|-------|
| `--space-xs` | `4px` / `0.25rem` | Tight gaps |
| `--space-sm` | `8px` / `0.5rem` | Icon gaps, inline spacing |
| `--space-md` | `16px` / `1rem` | Standard padding |
| `--space-lg` | `24px` / `1.5rem` | Section padding |
| `--space-xl` | `32px` / `2rem` | Large gaps |
| `--space-2xl` | `48px` / `3rem` | Section margins |
| `--space-3xl` | `64px` / `4rem` | Hero padding |

### Shadow Depths

| Level | Value | Usage |
|-------|-------|-------|
| `--shadow-sm` | `0 1px 2px rgba(0,0,0,0.05)` | Subtle lift |
| `--shadow-md` | `0 4px 6px rgba(0,0,0,0.1)` | Cards, buttons |
| `--shadow-lg` | `0 10px 15px rgba(0,0,0,0.1)` | Modals, dropdowns |
| `--shadow-xl` | `0 20px 25px rgba(0,0,0,0.15)` | Hero images, featured cards |

---

## Component Specs

### Buttons

```css
/* Primary Button */
.btn-primary {
  background: #22C55E;
  color: white;
  padding: 12px 24px;
  border-radius: 8px;
  font-weight: 600;
  transition: all 200ms ease;
  cursor: pointer;
}

.btn-primary:hover {
  opacity: 0.9;
  transform: translateY(-1px);
}

/* Secondary Button */
.btn-secondary {
  background: transparent;
  color: #0F172A;
  border: 2px solid #0F172A;
  padding: 12px 24px;
  border-radius: 8px;
  font-weight: 600;
  transition: all 200ms ease;
  cursor: pointer;
}
```

### Cards

```css
.card {
  background: #020617;
  border-radius: 12px;
  padding: 24px;
  box-shadow: var(--shadow-md);
  transition: all 200ms ease;
  cursor: pointer;
}

.card:hover {
  box-shadow: var(--shadow-lg);
  transform: translateY(-2px);
}
```

### Inputs

```css
.input {
  padding: 12px 16px;
  border: 1px solid #E2E8F0;
  border-radius: 8px;
  font-size: 16px;
  transition: border-color 200ms ease;
}

.input:focus {
  border-color: #0F172A;
  outline: none;
  box-shadow: 0 0 0 3px #0F172A20;
}
```

### Modals

```css
.modal-overlay {
  background: rgba(0, 0, 0, 0.5);
  backdrop-filter: blur(4px);
}

.modal {
  background: white;
  border-radius: 16px;
  padding: 32px;
  box-shadow: var(--shadow-xl);
  max-width: 500px;
  width: 90%;
}
```

---

## Style Guidelines

**Style:** Dark Mode (OLED)

**Keywords:** Dark theme, low light, high contrast, deep black, midnight blue, eye-friendly, OLED, night mode, power efficient

**Best For:** Night-mode apps, coding platforms, entertainment, eye-strain prevention, OLED devices, low-light

**Key Effects:** Minimal glow (text-shadow: 0 0 10px), dark-to-light transitions, low white emission, high readability, visible focus

### Page Pattern

**Pattern:** Fixed Sidebar Dashboard (Admin/Operator App)

SmartGPON is a **multi-view internal tool**, not a landing page. Apply dashboard conventions:

| Element | Rule |
|---------|------|
| **Layout** | Fixed left sidebar (250px) + scrollable main content |
| **Sidebar** | Dark (`#0F172A`) with icon+label nav items |
| **Active state** | Accent border-left (`#22C55E`) + lighter background |
| **Header** | Sticky top bar: breadcrumb + notifications + user avatar |
| **Content** | Cards on `#020617` bg, max-width `1400px`, padded `px-4 py-3` |
| **Tables** | `table-dark table-hover table-striped` + `overflow-x-auto` wrapper |
| **Status badges** | Bootstrap badges: success=green, danger=red, warning=amber, info=blue |
| **Charts** | Chart.js with dark theme — `backgroundColor: '#1E293B'`, white labels |
| **Modals** | Bootstrap modals, dark background `#0F172A`, border `#1E293B` |

---

## Anti-Patterns (Do NOT Use)

- ❌ Light mode default
- ❌ Slow rendering

### Additional Forbidden Patterns

- ❌ **Emojis as icons** — Use Bootstrap Icons (`bi bi-*`) exclusively
- ❌ **Missing cursor:pointer** — All clickable elements must have cursor:pointer
- ❌ **Layout-shifting hovers** — Avoid scale transforms that shift layout
- ❌ **Low contrast text** — Maintain 4.5:1 minimum contrast ratio
- ❌ **Instant state changes** — Always use transitions (150-300ms)
- ❌ **Invisible focus states** — Focus states must be visible for a11y
- ❌ **Hardcoded French strings in JS** — Render text server-side in Razor, not JS

---

## SmartGPON-Specific Conventions

### Bootstrap 5 Dark Theme Overrides

```css
/* Razor _Layout.cshtml <head> */
:root {
  --color-primary:    #0F172A;
  --color-secondary:  #1E293B;
  --color-accent:     #22C55E;
  --color-bg:         #020617;
  --color-text:       #F8FAFC;
  --color-muted:      #94A3B8;
  --color-border:     #1E293B;
}

body { background: var(--color-bg); color: var(--color-text); }

/* Sidebar */
.sidebar { background: var(--color-primary); width: 250px; min-height: 100vh; }
.sidebar .nav-link.active { border-left: 3px solid var(--color-accent); background: #1E293B; }

/* Cards */
.card { background: #0F172A; border: 1px solid var(--color-border); border-radius: 12px; }

/* Tables */
.table-dark { --bs-table-bg: #0F172A; --bs-table-striped-bg: #1E293B; }
```

### Chart.js Dark Config (default for all charts)

```js
Chart.defaults.color = '#94A3B8';
Chart.defaults.borderColor = '#1E293B';
Chart.defaults.backgroundColor = '#1E293B';
```

### Status Color Map (GPON domain)

| Status | Bootstrap class | Hex |
|--------|----------------|-----|
| Actif / OK | `badge bg-success` | `#22C55E` |
| En cours | `badge bg-info` | `#38BDF8` |
| En attente | `badge bg-warning` | `#F59E0B` |
| Erreur / Alerte | `badge bg-danger` | `#EF4444` |
| Inactif | `badge bg-secondary` | `#64748B` |
| Approuvé | `badge bg-success` | `#22C55E` |
| Rejeté | `badge bg-danger` | `#EF4444` |
| En revue | `badge bg-warning text-dark` | `#F59E0B` |

### RBAC-Aware UI Rules

- Superviseur: all actions visible
- Admin: no user management buttons
- Technicien: read-only on sensitive views — hide `btn-delete`, `btn-approve`
- Always check `@User.IsInRole(...)` in Razor before rendering action buttons

---

## Pre-Delivery Checklist

Before delivering any UI code, verify:

- [ ] Icons use Bootstrap Icons class (`bi bi-*`), no emojis
- [ ] `cursor-pointer` on all clickable cards/rows/buttons
- [ ] Hover states with smooth transitions (150-300ms)
- [ ] Dark bg text contrast ≥ 4.5:1 (`#F8FAFC` on `#0F172A` = ✅ 13:1)
- [ ] Focus states visible for keyboard navigation
- [ ] `prefers-reduced-motion` respected
- [ ] Tables wrapped in `overflow-x-auto` for mobile
- [ ] No content hidden behind sticky navbar (add `padding-top`)
- [ ] French labels consistent with existing views
- [ ] RBAC: action buttons guarded by `@User.IsInRole()`
