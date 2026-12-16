# Onglet "Informations" - Guide d'utilisation

## Vue d'ensemble

Un nouvel onglet **"Informations"** est maintenant disponible en premier dans les paramètres du plugin BDH Active Shifter – Enhanced Controls. Cet onglet fournit des informations essentielles sur :

1. **La version locale du plugin**
2. **La dernière version disponible sur GitHub**
3. **L'état du plugin officiel BDH**
4. **Les versions compatibles**
5. **Un lien vers le repository GitHub**

## Contenu de l'onglet

### Section 1️⃣ : Version locale du plugin
```
Local Plugin Version:
0.5.5.9
```
✅ **Affichée immédiatement** - Pas de chargement nécessaire

### Section 2️⃣ : Dernière version disponible
```
Latest Available Version:
[Chargement en cours...]
```
- 🟢 **Vert** si compatible (0.5.x)
- 🔴 **Rouge** si incompatible (non-0.5.x)
- 🟠 **Orange** si erreur de récupération

**Chargée depuis** : https://api.github.com/repos/hugues/bdh-activeshifter-enhancedcontrols/releases/latest

### Section 3️⃣ : Plugin officiel BDH
```
Official BDH Plugin:
[Vérification en cours...]
```
Affiche l'une de ces valeurs :
- 🟢 `Installed - Version: X.Y.Z` (plugin détecté)
- 🔴 `Not installed` (plugin absent)
- 🟠 `Unable to verify` (erreur lors de la vérification)

### Section 4️⃣ : Versions compatibles
```
Compatible Versions:
0.5.x
```
✅ **Statique** - Indique les versions du plugin supportées

### Section 5️⃣ : Repository GitHub
```
Repository:
https://github.com/hugues/bdh-activeshifter-enhancedcontrols
```
🔗 **Cliquable** - Ouvre le repository dans votre navigateur par défaut

## Schéma de couleurs

| Couleur | Signification |
|---------|---------------|
| 🟢 Vert | ✅ Statut OK / Compatible / Installé |
| 🔴 Rouge | ❌ Problème / Incompatible / Non installé |
| 🟠 Orange | ⏳ Chargement en cours / Erreur mineure |

## Comportement asynchrone

L'onglet Informations charge les données depuis GitHub **en arrière-plan** sans interrompre votre utilisation du plugin.

```
Timeline:
│
├─ Affichage immédiat:
│  ├─ Version locale (0.5.5.9) ✅
│  ├─ Versions compatibles (0.5.x) ✅
│  └─ Lien GitHub ✅
│
└─ Chargement asynchrone (1-2 secondes):
   ├─ Dernière version depuis GitHub 📡
   └─ Statut du plugin officiel BDH 🔍
```

## Gestion des erreurs

L'onglet est **robuste** et **ne bloque jamais** votre utilisation :

| Situation | Résultat |
|-----------|----------|
| **GitHub indisponible** | Message "Unable to fetch" (orange) |
| **Connexion Internet lente** | Attente + affichage du résultat |
| **Plugin BDH absent** | "Not installed" (rouge) |
| **Erreur de parsing** | Message d'erreur gracieux |

## Localisation

Toutes les chaînes de l'onglet peuvent être localisées. Les clés de localisation utilisées :

| Clé | Défaut | Utilisé pour |
|-----|--------|-------------|
| `BDHEnhancedControls_InformationsTab` | "Informations" | Titre de l'onglet |
| `BDHEnhancedControls_InformationsTitle` | "BDH Active Shifter – Enhanced Controls - Information" | Titre du contenu |
| `BDHEnhancedControls_LocalVersion` | "Local Plugin Version:" | Label version locale |
| `BDHEnhancedControls_LatestVersion` | "Latest Available Version:" | Label version GitHub |
| `BDHEnhancedControls_Loading` | "Loading..." | État de chargement |
| `BDHEnhancedControls_OfficialPlugin` | "Official BDH Plugin:" | Label plugin officiel |
| `BDHEnhancedControls_Checking` | "Checking..." | État de vérification |
| `BDHEnhancedControls_CompatibleVersions` | "Compatible Versions:" | Label compatibilité |
| `BDHEnhancedControls_Repository` | "Repository:" | Label lien GitHub |

## Cas d'usage

### ✅ Vérifier si votre plugin est à jour
1. Ouvrez les paramètres du plugin
2. Cliquez sur l'onglet "Informations"
3. Regardez la version dans **Latest Available Version**
4. Comparez avec **Local Plugin Version**

### ✅ Vérifier la présence du plugin officiel BDH
1. Ouvrez les paramètres du plugin
2. Cliquez sur l'onglet "Informations"
3. Vérifiez **Official BDH Plugin**
4. Si rouge: installez-le depuis SimHub

### ✅ Consulter le code source
1. Ouvrez les paramètres du plugin
2. Cliquez sur l'onglet "Informations"
3. Cliquez sur le lien **Repository** en bas
4. Vous êtes redirigé vers GitHub

## Notes techniques

- 📡 Les appels à GitHub API utilisent l'endpoint `/releases/latest`
- 🔄 Le chargement est **asynchrone** (ne bloque pas l'UI)
- 🛡️ Les erreurs réseau sont **silencieuses** (pas de crash)
- 🔗 Le parsing JSON est **manuel** (zéro dépendance externe)
- 🔐 Aucune authentification requise (API publique)
- ⏱️ Timeout: 10 secondes par défaut

## Limitations

- ❌ Ne met pas à jour automatiquement le plugin (vérification seulement)
- ❌ Ne fonctionne que si l'interface SimHub est ouverte
- ❌ Nécessite une connexion Internet pour GitHub
- ❌ Affiche la dernière **release**, pas les branches de développement

## Dépannage

### "Unable to fetch" en orange
**Cause** : Problème de connexion à GitHub
**Solution** : Vérifiez votre connexion Internet, puis réouvrez les paramètres

### "Not installed" pour le plugin officiel
**Cause** : Plugin BDH non trouvé dans SimHub
**Solution** : Téléchargez et installez le plugin officiel BDH depuis SimHub

### Versions différentes
**Cause** : Une nouvelle version est disponible sur GitHub
**Solution** : Mettez à jour le plugin (voir le repository)

---

**Version de ce guide** : 1.0  
**Date** : 2026-12-08  
**Plugin** : BDH Active Shifter – Enhanced Controls v0.5.5.9
