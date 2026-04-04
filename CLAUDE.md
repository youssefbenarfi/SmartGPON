# SmartGPON — Instructions Claude

## UI/UX Skill

Quand l'utilisateur dit **"utilise UI/UX skill"** (ou toute variante : "uipro", "design system", "suis le design system") :
1. Utilise la skill **UI/UX Pro Max** installée dans `.claude/skills/ui-ux-pro-max/` (initialisée via `uipro init --ai claude`)
2. Utilise la skill **frontend-design** (plugin installé) pour la génération du code frontend
3. Lis **`design-system/smartgpon/MASTER.md`** avant tout travail sur une vue
4. Si une page spécifique existe dans `design-system/smartgpon/pages/[page].md`, ses règles ont priorité sur le MASTER
5. Commande de recherche : `py .claude/skills/ui-ux-pro-max/scripts/search.py`
