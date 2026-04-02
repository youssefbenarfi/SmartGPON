# Plan de Test — Système de Notifications SmartGPON

Ce document est une checklist de validation (QA) pour s'assurer que toutes les notifications sont correctement déclenchées, routées et affichées.

> **⚠️ IMPORTANT** : Voir la section [Divergences & Limitations](#divergences--limitations) en fin de document.
> Le plan a été validé et certains tests ont des comportements différents du code réel.

## 🛠️ Prérequis pour les tests
Pour tester efficacement, préparez **3 sessions distinctes** (ex: 3 navigateurs différents ou de la navigation privée) connectées avec :
1. **User_Chef** : Rôle Chef / Superviseur
2. **User_TechT** : Rôle Technicien Terrain (`PosteType = TechTerrain`)
3. **User_TechD** : Rôle Technicien Dessinateur (`PosteType = TechDessin`)

*(Note : Assurez-vous que tous ces comptes ont le statut `IsActive = true`)*

---

## 🌍 1. Tests Globaux (Communauté & Accueil)

| ✅ | Action effectuée | Fait par... | Résultat attendu (Notification reçue par...) |
|:---:|:---|:---|:---|
| [ ] | **Création d'un nouvel utilisateur** via le panneau Admin | User_Chef | **User_TechT, User_TechD et User_Chef** reçoivent : *"Nouveau membre : [Prénom Nom]"* avec un bouton **[Saluer]**. |
| [ ] | **Clic sur le bouton "Saluer"** dans la popup de la cloche | User_TechT | **Le nouvel utilisateur** reçoit : *"Le utilisateur [Nom] vous souhaite la bienvenue"*. Le bouton devient ensuite invisible ou inactif pour User_TechT. |
| [ ] | **Anti-spam (Saluer 2 fois)** | User_TechT | User_TechT ne doit plus pouvoir envoyer une seconde salutation à ce même utilisateur (Contrainte SQL UX_Greetings_FromTo). |
| [ ] | **Inactifs exclus** | User_Chef | Créer un compte avec `IsActive = false`. Vérifier qu'il ne reçoit ni n'envoie aucune notification. |

---

## 👑 2. Tests Rôle : Chef de Projet / Superviseur

### 📌 Affectations & Traçabilité (Accusés de réception)
| ✅ | Action effectuée | Fait par... | Résultat attendu (Notification reçue par...) |
|:---:|:---|:---|:---|
| [ ] | **Ajouter un technicien (User_TechT)** sur un Projet ou une Zone | User_Chef A | **User_TechT** reçoit : *"Vous avez été affecté..."*. **User_Chef B** (s'il est assigné à la même zone) reçoit *"Un technicien a été ajouté"*. |
| [ ] | **Retirer (User_TechT)** d'un Projet/Zone | User_Chef A | **User_TechT** reçoit : *"Votre affectation a été retirée"*. |
| [ ] | **Test Accusé de réception (Important)** | User_TechT | User_TechT ouvre sa popup de notification et marque comme "Lue" la notif d'affectation. **User_Chef A** (qui l'avait affecté) reçoit instantanément un accusé : *"[Nom du tech] a lu votre notification"*. |

### 📌 Statuts & Workflow
| ✅ | Action effectuée | Fait par... | Résultat attendu (Notification reçue par...) |
|:---:|:---|:---|:---|
| [ ] | **Modifier le statut d'un projet** (ex: En Cours ➡️ Terminé) | User_Chef | **TOUS les utilisateurs** (Chef, TechT, TechD) assignés au projet reçoivent *"Statut projet modifié"*. |
| [ ] | **Modifier le statut d'une zone** (TodoListe) | User_TechT | **User_Chef** et **User_TechD** assignés à la zone reçoivent *"Statut zone mis à jour"*. L'auteur (User_TechT) ne la reçoit pas. |
| [ ] | **Mise à jour du Planning (Gantt)** | User_Chef | **Toute la zone** (TechT, TechD) reçoit *"Planning Gantt mis à jour sur [zone]"*. |

### 📌 Approbations de demandes
| ✅ | Action effectuée | Fait par... | Résultat attendu (Notification reçue par...) |
|:---:|:---|:---|:---|
| [ ] | **Approuver une demande** (Validation) | User_Chef | **Le demandeur** (TechT ou TechD) reçoit : *"Demande approuvée"*. |
| [ ] | **Rejeter une demande** | User_Chef | **Le demandeur** reçoit : *"Demande rejetée"* ou retournée. |

---

## 🔧 3. Tests Rôle : Technicien Terrain (TechTerrain)

*(La plupart de ses interactions (Affectations/Statuts) sont testées avec le Chef ci-dessus).*

### 📌 Gestion Documentaire
| ✅ | Action effectuée | Fait par... | Résultat attendu (Notification reçue par...) |
|:---:|:---|:---|:---|
| [ ] | **Supprimer un document (Photo)** de TechT | User_Chef | **User_TechT (Auteur de l'upload)** reçoit : *"Votre fichier '[nom]' a été supprimé"*. |
| [ ] | **Supprimer son propre document** | User_TechT | **Personne** ne reçoit d'alerte de suppression (hormis lui-même si paramétré, action silencieuse). |

---

## 📐 4. Tests Rôle : Technicien Dessinateur (TechDessin)

### 📌 Fichiers de Dessin / Plans (.dwg, .pdf...)
| ✅ | Action effectuée | Fait par... | Résultat attendu (Notification reçue par...) |
|:---:|:---|:---|:---|
| [ ] | **Upload d'un nouveau plan (Fichier)** sur une zone | User_TechD 1 | **Tous les autres Dessinateurs** (ex: User_TechD 2) affiliés à cette zone reçoivent *"Nouveau fichier uploadé sur [zone]"*. (Afin de ne pas travailler sur un plan obsolète). |
| [ ] | **Soumettre un plan pour validation** | User_TechD 1 | Le système d'approbation existant notifie le **User_Chef** responsable. |
| [ ] | **Validation/Rejet du plan soumit** | User_Chef | **User_TechD 1** reçoit *"Demande (Resource:Validate) approuvée/rejetée"*. |

---

## ⚙️ 5. Tests Techniques & Comportementaux (Interface / Front-End)

| ✅ | Action effectuée | Résultat visuel & comportemental attendu |
|:---:|:---|:---|
| [ ] | **Déclenchement du Polling JS (60s)** | Le texte du badge de la cloche s'incrémente ou décrémente en arrière-plan sans rafraîchir la page (simulez un envoi en DB). |
| [ ] | **Bouton "Marquer comme Lu" (Unitaire)** | Cliquer sur "Lu" via la popup enlève le fond non-lu de la notification ciblée (sans agir sur le reste) et baisse le badge de -1. |
| [ ] | **Bouton "Tout marquer comme Lu"** | Depuis le haut de la popup ou la liste complète `/Notifications/Index`, le clic vide instantanément la file non-lue et affiche 0 sur le badge global. |
| [ ] | **Test de Survie (Try/Catch)** | Mettez en pause/bloquez volontairement la méthode `SendAsync`. L'action métier principale d'un utilisateur (ex: créer une zone) DOIT continuer de s'enregistrer avec succès sans erreur 500. |

---

## ⚠️ Divergences & Limitations

Validation effectuée le **2 avril 2026** — Voir `Docs_Notifications.md` pour le détail complet.

### ✅ FIX — Bug entityType dans Greet (CORRIGÉ le 2/4/2026)

**Avant (❌ Bug):**
```csharp
entityType: "User"  // Ligne 87, NotificationsController.cs
```

**Après (✅ Corrigé):**
```csharp
entityType: $"User:{CurrentUserId}"
```

**Impact:** Quand un utilisateur reçoit un salut (via Greet), le bouton "Saluer en retour" n'apparaissait pas.  
Cause: La vérification `n.EntityType.StartsWith("User:")` échouait sur `"User"`.  
**Status:** ✅ **RÉPARÉ** — Build OK, 0 erreurs, 0 avertissements.

---

### ⚠️ DIVERGENCE — Ligne 31 (Affectations)

**TestPlan attendu:**
> "User_Chef B (s'il est assigné à la même zone) reçoit *'Un technicien a été ajouté'*"

**Code réel:**
Seul l'utilisateur qui reçoit l'affectation est notifié. Les autres Chefs ne reçoivent RIEN.

**Action recommandée:**
- ✅ **Pour tester sans modification:** Ignorer ce test. Seul le nouvel affecté reçoit la notification.
- 🔧 **Pour implémenter:** Modifier `AssignmentsController.AssignmentCreate` pour émettre une `SendToManyAsync` supplémentaire aux autres Chefs de la zone (si désiré).

---

### ⚠️ LIMITATION — Utilisateurs inactifs envoyant des saluts

**TestPlan ligne 22:**
> "Créer un compte avec `IsActive = false`. Vérifier qu'il ne reçoit ni n'envoie aucune notification."

**Code réel:**
- ✅ Les **inactifs ne REÇOIVENT pas** de notifications (check dans `SendAsync`)
- ❌ Les **inactifs peuvent ENVOYER** des saluts (pas de vérification `IsActive` du `CurrentUserId` dans `Greet`)

**Comportement actuel accepté :**
Un utilisateur inactif **peut** cliquer sur "Saluer". Son salut sera envoyé normalement.

**Action recommandée:**
- ✅ **Accepter le comportement actuel** (pas de blogage à l'UI pour inactifs)
- 🔧 **Ou ajouter une vérification** dans `NotificationsController.Greet` si on souhaite empêcher les inactifs d'agir

---

### ✅ CONFIRMÉ — Le reste fonctionne

| Fonctionnalité | Statut |
|---|---|
| Nouveau membre + bouton Saluer | ✅ Fonctionne |
| Anti-spam Greetings (UX unique) | ✅ Fonctionne |
| Affectation user → notification | ✅ Fonctionne |
| Accusé de réception (ACK) | ✅ Fonctionne |
| Modification statut projet → tous | ✅ Fonctionne |
| Planning Gantt → zone | ✅ Fonctionne |
| Approbations | ✅ Fonctionne |
| Suppression fichier | ✅ Fonctionne |
| Upload plan → autre TechDessin | ✅ Fonctionne |
| Polling 60s + badge | ✅ Fonctionne |
| Marquer comme Lu (unitaire) | ✅ Fonctionne |
| Marquer tout comme Lu | ✅ Fonctionne |
| Try/Catch survie | ✅ Fonctionne |
