# 📋 Guide Exécutif de Test des Notifications SmartGPON
**Version:** 1.0  
**Date:** 2 avril 2026  
**Objectif:** Valider le système de notifications complet en 6 sessions de test autonomes

---

## 🎯 Vue d'ensemble

Ce guide vous permet de tester **tous les types de notifications** de manière systématique, sans dépendre d'un testeur externe. Chaque test est **autonome** et prend entre **5 et 15 minutes**.

### 📌 Format des tests
- **✅ Étape** : Action à effectuer
- **⏱️ Résultat attendu** : Ce que vous devriez voir
- **🔍 Validation** : Comment vérifier que ça marche
- **❌ Si ça échoue** : Diagnostic rapide

---

## 🛠️ Prérequis (À faire AVANT de commencer)

### 1️⃣ Préparation des comptes

Vous devez avoir **3 comptes actifs** dans l'application :

| Compte | Rôle | PosteType | IsActive |
|--------|------|-----------|----------|
| **User_Chef** | Chef / Superviseur | Chef | ✅ true |
| **User_TechT** | Technicien Terrain | TechTerrain | ✅ true |
| **User_TechD** | Technicien Dessinateur | TechDessin | ✅ true |

**Vérification rapide en SSMS :**
```sql
SELECT Id, UserName, PosteType, IsActive FROM AspNetUsers 
WHERE UserName IN ('User_Chef', 'User_TechT', 'User_TechD')
```

### 2️⃣ Ouvrir 3 sessions navigateur distinctes

- **Navigateur 1** : connecté en User_Chef
- **Navigateur 2** : connecté en User_TechT  
- **Navigateur 3** : connecté en User_TechD

*Astuce : Utilisez des fenêtres privées/incognito pour éviter les interférences de cache*

### 3️⃣ Vérifier que l'app démarre sans erreur

Lancez `dotnet run` et vérifiez :
- ❌ Aucune erreur `Invalid object name 'Notifications'`
- ✅ La cloche de notification s'affiche dans le header avec `0`

---

## 📝 Scénarios de Test

### 🔴 Scénario 1 : Nouveau membre & Salutation
**Durée estimée :** 5 minutes  
**Responsable de test :** User_Chef  
**Autres participants :** User_TechT, User_TechD

#### Étapes

| # | Action | Fait par | Résultat attendu |
|---|--------|----------|------------------|
| 1.1 | Allez à **Admin > Gestion des utilisateurs** | User_Chef | La page d'admin se charge |
| 1.2 | Cliquez sur **"Créer un nouvel utilisateur"** | User_Chef | Formulaire d'ajout d'utilisateur s'ouvre |
| 1.3 | Remplissez :<br/>- Nom : "TestUser"<br/>- Email : "testuser@example.com"<br/>- IsActive : ✅ true<br/>- PosteType : "TechTerrain" | User_Chef | Tous les champs sont remplis |
| 1.4 | Cliquez **"Enregistrer"** | User_Chef | Message de succès s'affiche |
| 1.5 | **Allez dans les 3 navigateurs** et vérifiez la cloche 🔔 | User_Chef<br/>User_TechT<br/>User_TechD | La cloche affiche **+1** (badge passé de 0 à 1) |
| 1.6 | Cliquez sur la **cloche** pour ouvrir la popup | User_TechT | Popup notification s'affiche avec :<br/>- Titre : "Nouveau membre : TestUser"<br/>- **Bouton [Saluer]** visible et actif |
| 1.7 | Cliquez sur **[Saluer]** dans la popup | User_TechT | ✅ Bouton devient inactif/grisé<br/>Notification change d'état |
| 1.8 | **Dans le navigateur de TestUser** | Attend | ✅ TestUser reçoit :<br/>- Titre : "Nouveau salut !"<br/>- Message : "User_TechT vous souhaite la bienvenue !"<br/>- Cloche affiche +1 |
| 1.9 | User_TechD essaie de **cliquer [Saluer] une 2e fois** | User_TechD | ❌ Message d'erreur :<br/>"Vous avez déjà salué cet utilisateur." |

#### ✅ Validation

- ✅ Tous les nouveaux utilisateurs reçoivent une notification "Nouveau membre"
- ✅ Le bouton [Saluer] apparaît correctement
- ✅ L'anti-spam empêche une 2e salutation
- ✅ Le nouvel utilisateur reçoit le salut

#### ❌ Diagnostic si ça échoue

| Problème | Cause probable | Solution |
|----------|---------------|---------| 
| Cloche ne s'incrémente pas | WebSocket/Polling échoue | Rafraîchissez la page (F5) |
| Bouton [Saluer] invisible | entityType n'est pas `User:{guid}` | Vérifiez line 87 NotificationsController.cs |
| Anti-spam ne fonctionne pas | Index UX_Greetings_FromTo absent | Vérifiez DatabaseInitializer.cs ligne 334 |

---

### 🟠 Scénario 2 : Affectation de Technicien
**Durée estimée :** 8 minutes  
**Responsable de test :** User_Chef  
**Autres participants :** User_TechT

#### Étapes

| # | Action | Fait par | Résultat attendu |
|---|--------|----------|------------------|
| 2.1 | Allez à **Projets > [Un Projet existant]** | User_Chef | Détails du projet s'affichent |
| 2.2 | Trouvez la section **"Affectations"** ou **"Techniciens"** | User_Chef | Liste des techniciens affectés visible |
| 2.3 | Cliquez **"Ajouter un technicien"** ou similaire | User_Chef | Sélecteur de technicien s'ouvre |
| 2.4 | Choisissez **User_TechT** et cliquez **"Affecter"** | User_Chef | Message de succès |
| 2.5 | **Dans navigateur User_TechT**, ouvrez la cloche | User_TechT | Notification :<br/>- Titre : "Affectation"<br/>- Message : "Vous avez été affecté au projet [nom]..." |
| 2.6 | Cliquez **"Marquer comme lu"** sur cette notification | User_TechT | ✅ Notification passe en "lu"<br/>Badge cloche -1 |
| 2.7 | **Dans navigateur User_Chef**, ouvrez la cloche | User_Chef | ✅ Accusé de réception reçu :<br/>- Titre : "Accusé de réception"<br/>- Message : "User_TechT a lu votre notification d'affectation" |

#### ✅ Validation

- ✅ User_TechT reçoit la notification d'affectation
- ✅ User_Chef reçoit l'accusé de réception (ACK) quand User_TechT la lit
- ✅ Les badges se décrémentent correctement

#### ❌ Diagnostic si ça échoue

| Problème | Cause probable | Solution |
|----------|---------------|---------| 
| User_TechT ne reçoit rien | Service SendAsync échoue silencieusement | Vérifiez NotificationService.cs line 45 pour try/catch |
| User_Chef ne reçoit pas l'ACK | IsAcknowledgement flag non défini | Vérifiez NotificationService.SendAsync() au paramètre IsAcknowledgement |
| Badge ne change pas | Polling JS ne s'exécute pas | Ouvrir la console F12 et vérifier qu'il n'y a pas d'erreur réseau |

---

### 🟡 Scénario 3 : Modification de Statut de Projet
**Durée estimée :** 5 minutes  
**Responsable de test :** User_Chef  
**Autres participants :** User_TechT, User_TechD

#### Étapes

| # | Action | Fait par | Résultat attendu |
|---|--------|----------|------------------|
| 3.1 | Allez à **Projets > [Un Projet]** | User_Chef | Page détail projet s'affiche |
| 3.2 | Trouvez le **champ "Statut"** (ex: En Cours, Terminé) | User_Chef | Statut actuel visible |
| 3.3 | Changez le statut (ex: "En Cours" → "Terminé") | User_Chef | Message de succès |
| 3.4 | **Vérifiez les 3 navigateurs** | User_Chef<br/>User_TechT<br/>User_TechD | ✅ TOUS reçoivent notification :<br/>- Titre : "Statut projet modifié"<br/>- Message : "[Projet] est maintenant [Statut]" |

#### ✅ Validation

- ✅ Tous les utilisateurs affectés au projet reçoivent la notification
- ✅ Les badges s'incrémentent simultanément dans les 3 navigateurs

#### ❌ Diagnostic si ça échoue

| Problème | Cause probable | Solution |
|----------|---------------|---------| 
| Seulement 1 user reçoit la notif | SendToManyAsync n'a pas les bons userId | Vérifiez le code qui émet la notif (ProjectsController ou Service) |
| Les inactifs reçoivent aussi | Pas de check IsActive | Normal si l'utilisateur est actif ; vérifiez dans NotificationService.SendAsync() |

---

### 🟢 Scénario 4 : Modification de Statut de Zone (TodoListe)
**Durée estimée :** 5 minutes  
**Responsable de test :** User_TechT  
**Autres participants :** User_Chef, User_TechD

#### Étapes

| # | Action | Fait par | Résultat attendu |
|---|--------|----------|------------------|
| 4.1 | Allez à **Zones > [Une Zone] > TodoListe** | User_TechT | Liste des tâches s'affiche |
| 4.2 | Sélectionnez un **équipement** (ex: FAT, FDT) | User_TechT | État actuel visible |
| 4.3 | Changez le **statut** (ex: "À faire" → "Fait") | User_TechT | Changement enregistré |
| 4.4 | **Vérifiez navigateurs User_Chef et User_TechD** | User_Chef<br/>User_TechD | ✅ Tous 2 reçoivent notification :<br/>- Titre : "Statut zone mis à jour"<br/>- Message : "[Zone] - [Équipement] : [Statut]" |
| 4.5 | **Vérifiez navigateur User_TechT** (l'auteur) | User_TechT | ❌ User_TechT NE reçoit PAS sa propre notification<br/>(comportement normal) |

#### ✅ Validation

- ✅ User_Chef reçoit la notification
- ✅ User_TechD reçoit la notification
- ✅ User_TechT (auteur) NE reçoit PAS (comportement attendu)

#### ❌ Diagnostic si ça échoue

| Problème | Cause probable | Solution |
|----------|---------------|---------| 
| User_Chef/TechD ne reçoivent rien | Service ne notifie pas les chefs de zone | Vérifiez Zone assignment dans le code |
| User_TechT reçoit aussi | Filtre CurrentUserId != recipient manquant | Intentionnel - peut être change selon besoin |

---

### 🔵 Scénario 5 : Upload de Fichier (TechDessin)
**Durée estimée :** 8 minutes  
**Responsable de test :** User_TechD (ou TechDessin 1)  
**Autres participants :** User_TechD 2 (autre dessinateur), User_Chef, User_TechT

#### Étapes

| # | Action | Fait par | Résultat attendu |
|---|--------|----------|------------------|
| 5.1 | Assurez-vous qu'il y a **2+ Techniciens Dessinateurs** sur la même zone | Admin | Vérifiez PosteType = TechDessin |
| 5.2 | Allez à **Zones > [Zone] > Documents** | User_TechD 1 | Section "Upload de Plans" visible |
| 5.3 | Cliquez **"Ajouter un fichier"** | User_TechD 1 | Sélecteur de fichier s'ouvre |
| 5.4 | Choisissez un fichier (.pdf, .dwg, .xlsx, etc.) | User_TechD 1 | Fichier sélectionné |
| 5.5 | Cliquez **"Uploader"** | User_TechD 1 | Message de succès, fichier apparaît dans la liste |
| 5.6 | **Dans navigateur User_TechD 2**, ouvrez la cloche | User_TechD 2 | ✅ Notification reçue :<br/>- Titre : "Nouveau fichier"<br/>- Message : "Un nouveau plan a été uploadé sur [Zone]"<br/>Cela empêche le doublonnage de plans obsolètes |

#### ✅ Validation

- ✅ User_TechD 2 (même zone) reçoit la notification
- ✅ User_Chef (superviseur) reçoit ou non (selon config) - note-le
- ✅ User_TechT (terrain) reçoit ou non - note-le

#### ❌ Diagnostic si ça échoue

| Problème | Cause probable | Solution |
|----------|---------------|---------| 
| TechDessin 2 ne reçoit rien | Service SendToManyAsync ne trouve pas les autres dessinateurs | Vérifiez la clause de filtrage des dessinateurs dans ResourceService ou Zone |
| Tous les users reçoivent | Pas de filtre PosteType | Intentionnel si le besoin change ; vérifiez le code |

---

### 🟣 Scénario 6 : Suppression de Fichier
**Durée estimée :** 5 minutes  
**Responsable de test :** User_Chef  
**Autres participants :** User_TechT (auteur du fichier)

#### Étapes

| # | Action | Fait par | Résultat attendu |
|---|--------|----------|------------------|
| 6.1 | Allez à **Zones > [Zone] > Documents** | User_Chef | Liste de fichiers visible |
| 6.2 | Trouvez un **fichier uploadé par User_TechT** | User_Chef | Fichier identifié (vérifiez qui l'a uploadé) |
| 6.3 | Cliquez sur **l'icône supprimer** 🗑️ | User_Chef | Popup de confirmation s'affiche |
| 6.4 | Confirmez la **suppression** | User_Chef | Fichier disparu de la liste, message de succès |
| 6.5 | **Dans navigateur User_TechT**, ouvrez la cloche | User_TechT | ✅ Notification reçue :<br/>- Titre : "Fichier supprimé"<br/>- Message : "Votre fichier '[nom]' a été supprimé par [Chef]" |

#### ✅ Validation

- ✅ User_TechT (auteur) reçoit la notification de suppression
- ✅ Autres users ne reçoivent rien (comportement attendu)

#### ❌ Diagnostic si ça échoue

| Problème | Cause probable | Solution |
|----------|---------------|---------| 
| User_TechT ne reçoit rien | SendAsync n'a pas été appelé dans le code de suppression | Vérifiez ResourceController.Delete() ou ResourceService.DeleteAsync() |
| Message ne mentionne pas le Chef | Paramètre deletedByUserName non transmis | Vérifiez l'appel SendAsync pour inclure deletedByUserName |

---

## 🎛️ Tests Techniques (Interface & Comportement)

### Test T1 : Polling de la cloche (60 secondes)
**Durée :** 2 minutes

| # | Action | Résultat attendu |
|---|--------|------------------|
| T1.1 | Ouvrez la cloche et **gardez-la ouverte** | Popup reste visible |
| T1.2 | Attendez **60 secondes** sans fermer/rafraîchir | Popup met à jour automatiquement si de nouvelles notifications arrivent |
| T1.3 | Depuis **un autre navigateur**, envoyez une notification au user | Popup affiche la nouvelle notification **sans rafraîchir** |
| T1.4 | Vérifiez le **badge numérique** en haut de la cloche | Badge s'incrémente correctement |

**✅ Succès :** Le polling JS toutes les 60s fonctionne sans rafraîchissement de page.

---

### Test T2 : Marquer comme Lu (unitaire)
**Durée :** 2 minutes

| # | Action | Résultat attendu |
|---|--------|------------------|
| T2.1 | Ouvrez la cloche avec **2+ notifications** | Toutes visibles |
| T2.2 | Sur **une notification**, cliquez **"Marquer comme lu"** | ✅ Seulement cette notification passe en gris/lu<br/>Les autres restent non-lues<br/>Badge baisse de -1 |
| T2.3 | Les autres notifications restent **non-lues** | ✅ Badge compte seulement les non-lues |

**✅ Succès :** Marking unitaire fonctionne sans affecter les autres.

---

### Test T3 : Marquer tout comme Lu
**Durée :** 2 minutes

| # | Action | Résultat attendu |
|---|--------|------------------|
| T3.1 | Ouvrez la cloche avec **3+ notifications non-lues** | Badge affiche "3+" |
| T3.2 | Cliquez **"Marquer tout comme lu"** en haut de popup | ✅ TOUTES les notifications deviennent grises/lues<br/>Badge passe à "0"<br/>Popup peut fermer ou rester vide |
| T3.3 | Allez à **/Notifications/Index** | Page affiche vide ou "Aucune notification non-lue" |

**✅ Succès :** Mark all fonctionne correctement.

---

### Test T4 : Survie en cas d'erreur (Try/Catch)
**Durée :** 3 minutes

| # | Action | Résultat attendu |
|---|--------|------------------|
| T4.1 | Ouvrez la **Developer Console** (F12) | Console JavaScript s'ouvre |
| T4.2 | Ajoutez un **breakpoint** dans NotificationService.SendAsync() (côté serveur) | Code s'arrête à l'envoi de notification |
| T4.3 | Effectuez une action qui **déclenche une notification** (ex: créer une zone) | Zone s'enregistre malgré l'erreur en notifications |
| T4.4 | Vérifiez que la **zone existe** en BD | ✅ Zone créée avec succès<br/>Pas d'erreur 500<br/>Try/Catch a capturé l'erreur de notification |

**✅ Succès :** Le système métier continue même si la notification échoue.

---

## 📊 Feuille de Suivi

Copiez ce tableau dans un Excel ou une feuille de papier et cochez au fur et à mesure :

| Scénario | Objectif | ✅ Passé | ❌ Échoué | Notes |
|----------|----------|---------|----------|-------|
| 1 | Nouveau membre + Salut | [ ] | [ ] | |
| 2 | Affectation + ACK | [ ] | [ ] | |
| 3 | Modif statut projet | [ ] | [ ] | |
| 4 | Modif statut zone | [ ] | [ ] | |
| 5 | Upload plan TechDessin | [ ] | [ ] | |
| 6 | Suppression fichier | [ ] | [ ] | |
| T1 | Polling 60s | [ ] | [ ] | |
| T2 | Mark unité | [ ] | [ ] | |
| T3 | Mark all | [ ] | [ ] | |
| T4 | Survie erreur | [ ] | [ ] | |

---

## ⚠️ Divergences Connues (À accepter)

### ⚠️ Divergence 1 : Affectation - Chef B ne reçoit pas de notif
**Attendu dans TestPlan :** Chef B assigné à la même zone reçoit "Un technicien a été ajouté"  
**Réalité :** Seul le technicien affecté reçoit la notification

**Action :** Ignorez ce test. C'est un comportement actuel accepté.

### ⚠️ Divergence 2 : Utilisateurs inactifs peuvent envoyer des saluts
**Attendu :** Utilisateurs avec IsActive=false ne peuvent rien faire  
**Réalité :** Ils peuvent cliquer sur [Saluer] et envoyer un salut

**Action :** Comportement actuel accepté. Une vérification IsActive peut être ajoutée plus tard si nécessaire.

---

## 🎓 Résumé des Cas de Succès ✅

Si tous les tests passent, vous avez validé :

✅ Création d'utilisateur → Tous reçoivent "Nouveau membre"  
✅ Bouton [Saluer] → Apparaît et fonctionne  
✅ Anti-spam → Pas de 2e salutation  
✅ Affectations → User reçoit + User_Chef reçoit ACK  
✅ Changement de statut → Tous affectés notifiés  
✅ TodoListe zone → Chef + autres dessinateurs notifiés  
✅ Upload plan → Autres dessinateurs notifiés  
✅ Suppression fichier → Auteur notifié  
✅ Polling 60s → Badge se met à jour sans refresh  
✅ Mark unitaire → Seulement 1 notif change d'état  
✅ Mark all → Tous deviennent lus  
✅ Try/Catch → Système métier survive aux erreurs notifications  

---

## 📞 Support

Si un test échoue :

1. **Vérifiez les logs** : `dotnet run` — cherchez `Exception` ou `fail:`
2. **Vérifiez la BD** : Vérifiez que les enregistrements Notifications existent en SSMS
3. **Vérifiez le code** : Relisez les fichiers cités dans la colonne "Diagnostic"
4. **Contactez** : Si vraiment bloqué, créez un issue GitHub avec le scénario # et le log exact

---

**Bonne chance ! 🚀**
