# Build & Package Guide - BDH External Controls

## Overview

Le script de packaging compile les binaires et produit un ZIP et un installateur Windows. Le ZIP contient notamment :
- `User.BDHExternalControls.dll` - Plugin principal
- `User.BDHExternalControls.pdb` - Symboles de débogage
- `fr/User.BDHExternalControls.resources.dll` - Ressources de localisation française

Le plugin cible .NET Framework 4.8.1, requis sur la machine qui exécute SimHub.
Pour compiler, installez un SDK .NET et les assemblies de référence .NET Framework 4.8.1.
Installez également WiX 5 (`dotnet tool install --global wix --version 5.0.2`) et les dépendances SimHub et BDH officielles.

Les packages sont stockés dans le dossier `releases/` avec un nom incluant:
- Le commit hash court (premiers 7 caractères)
- L'horodatage (YYYY-MM-DD_HH-MM-SS)

## Utilisation

### Option 1: Script PowerShell (Recommandé)

```powershell
cd "C:\Users\Grruzh\Documents\BDH-Active RevEng"
.\build-and-package.ps1
```

Le script va:
1. ✅ Compiler le projet en mode Release
2. ✅ Créer un fichier ZIP avec tous les binaires
3. ✅ Afficher les détails du package (taille, contenu, etc.)
4. ✅ Générer `releases/BDHEnhancedControls-Setup.msi` avec WiX (sources dans `installer/`)

Pour une publication GitHub, ajoutez ce MSI à la release avec son nom exact et
un tag correspondant à la version du projet. Le bouton de mise à jour dépend de
cet asset.

### Option 2: Batch File (Windows)

```cmd
build-and-package.bat
```

### Option 3: Module PowerShell

Importez et utilisez la fonction helper:

```powershell
Import-Module "C:\Users\Grruzh\Documents\BDH-Active RevEng\Build-Helper.psm1"
Build-BDHExternalControls
```

### Option 4: Après chaque commit (Automatique via Git Hook)

Le hook Git `post-commit` va automatiquement générer les binaires après chaque `git commit`.

Pour activer le hook sur Windows:
```powershell
# Le hook a déjà été créé à .git/hooks/post-commit
# Il s'exécutera automatiquement après chaque commit
```

## Structure des fichiers

```
BDH-Active RevEng/
├── build-and-package.ps1       # Script PowerShell principal
├── build-and-package.bat       # Wrapper batch pour Windows
├── Build-Helper.psm1           # Module PowerShell avec fonction helper
├── releases/                   # Dossier contenant les packages
│   └── User.BDHExternalControls_<hash>_<timestamp>.zip
├── bin/
│   └── Release/
│       └── net481/
│           ├── User.BDHExternalControls.dll
│           ├── User.BDHExternalControls.pdb
│           └── fr/
│               └── User.BDHExternalControls.resources.dll
└── ...
```

## Exemple de sortie

```
Building project...

La génération a réussi.
    0 Avertissement(s)
    0 Erreur(s)

Build successful!

Creating package: User.BDHExternalControls_b8f84ee_2026-12-06_22-20-18.zip

Package Details:
  Name: User.BDHExternalControls_b8f84ee_2026-12-06_22-20-18.zip
  Size: 24.47 KB
  Path: C:\Users\Grruzh\Documents\BDH-Active RevEng\releases\User.BDHExternalControls_b8f84ee_2026-12-06_22-20-18.zip
  Modified: 12/06/2026 22:20:21

Contents:
  - fr\User.BDHExternalControls.resources.dll (6.5 KB)
  - User.BDHExternalControls.dll (39 KB)
  - User.BDHExternalControls.pdb (15.46 KB)

Build and package complete!
Output: C:\Users\Grruzh\Documents\BDH-Active RevEng\releases\User.BDHExternalControls_b8f84ee_2026-12-06_22-20-18.zip
```

## Dépannage

### Erreur: "Exécution de scripts est désactivée"
Solution: Utilisez `build-and-package.bat` ou lancez PowerShell avec:
```powershell
powershell -ExecutionPolicy Bypass -NoProfile -File "build-and-package.ps1"
```

### Erreur: "Build failed"
1. Vérifiez que vous avez .NET SDK installé: `dotnet --version`
2. Vérifiez la syntaxe C# du code modifié
3. Exécutez `dotnet build` directement pour voir les erreurs

### Les fichiers ZIP ne se créent pas
1. Vérifiez que le dossier `releases/` existe
2. Vérifiez les permissions d'écriture dans le dossier du projet
3. Vérifiez que `Compress-Archive` est disponible (Windows Server 2012+ ou PowerShell 5.0+)

## Notes

- Les packages ZIP sont compressés en "Optimal" pour minimiser la taille
- Le `.pdb` est inclus pour faciliter le débogage
- Les fichiers de ressources français (`fr/`) sont inclus pour la localisation
- Chaque package est **indépendant** et **auto-contenu** (pas de dépendances externes)

## Prochaines améliorations

- [ ] Ajouter les fichiers de localisation additionnels (EN, etc.)
- [ ] Générer un changelog automatique par commit
- [ ] Uploader les packages vers GitHub Releases
- [ ] Créer un installateur MSI
- [ ] Ajouter des tests automatisés avant le build
