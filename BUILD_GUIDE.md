# Build & Package Guide - BDH External Controls

## Overview

Le script de packaging compile les binaires et produit un installateur Windows. Il inclut notamment :
- `User.BDHEnhancedControls.dll` - Plugin principal
- `User.BDHEnhancedControls.pdb` - Symboles de débogage
- `fr/User.BDHEnhancedControls.resources.dll` - Ressources de localisation française

Le plugin cible .NET Framework 4.8.1, requis sur la machine qui exécute SimHub.
Pour compiler, installez un SDK .NET et les assemblies de référence .NET Framework 4.8.1.
Installez également Inno Setup 6 et les dépendances SimHub et BDH officielles.

L'installateur est enregistré dans `releases/BDHEnhancedControls-Setup.exe`.

## Utilisation

### Option 1: Script PowerShell (Recommandé)

```powershell
cd "C:\Users\Grruzh\Documents\BDH-Active RevEng"
.\build-and-package.ps1
```

Le script va:
1. ✅ Compiler le projet en mode Release
2. ✅ Générer `releases/BDHEnhancedControls-Setup.exe` avec Inno Setup 6

Pour une publication GitHub, ajoutez cet EXE à la release avec son nom exact et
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
Build-BDHEnhancedControls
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
│   └── BDHEnhancedControls-Setup.exe
├── bin/
│   └── Release/
│       └── net481/
│           ├── User.BDHEnhancedControls.dll
│           ├── User.BDHEnhancedControls.pdb
│           └── fr/
│               └── User.BDHEnhancedControls.resources.dll
└── ...
```

## Exemple de sortie

```
Building project...

La génération a réussi.
    0 Avertissement(s)
    0 Erreur(s)

Build successful!

Building installer with Inno Setup 6...
Build and installer complete!
Installer: C:\Users\Grruzh\Documents\BDH-Active RevEng\releases\BDHEnhancedControls-Setup.exe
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

### L'installateur ne se crée pas
1. Vérifiez que le dossier `releases/` existe
2. Vérifiez les permissions d'écriture dans le dossier du projet
3. Vérifiez que le compilateur Inno Setup 6 est installé

## Notes

- Le `.pdb` est inclus pour faciliter le débogage
- Les fichiers de ressources français (`fr/`) sont inclus pour la localisation
- SimHub et le plugin BDH officiel doivent être installés séparément

## Prochaines améliorations

- [ ] Ajouter les fichiers de localisation additionnels (EN, etc.)
- [ ] Générer un changelog automatique par commit
- [ ] Uploader les packages vers GitHub Releases
- [ ] Créer un installateur MSI
- [ ] Ajouter des tests automatisés avant le build
