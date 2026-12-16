# Onglet "Informations" - Résumé des modifications

## Résumé
Un nouvel onglet **"Informations"** a été ajouté au plugin BDH Active Shifter – Enhanced Controls. Cet onglet affiche des informations essentielles sur le plugin et sa compatibilité.

## Modifications apportées

### 1. Fichier `BDHEnhancedControlsPlugin.cs`

#### Ajouts d'imports
- `using System.Net;` - Pour WebClient (récupération de données depuis GitHub)
- `using System.Threading.Tasks;` - Pour les opérations asynchrones

#### Nouvelles constantes (lignes ~31-36)
```csharp
private const string PluginVersion = "0.5.5.9";
private const string CompatibleVersionPattern = "0.5.x";
private const string GitHubApiUrl = "https://api.github.com/repos/hugues/bdh-activeshifter-enhancedcontrols";
private const string GitHubRepoUrl = "https://github.com/hugues/bdh-activeshifter-enhancedcontrols";
private const string OfficialBdhPluginName = "BDH H-Pattern Active Shifter";
```

#### Nouvelle méthode `CreateInformationsPanel()` (lignes ~79-195)
Crée le panneau UI contenant :
- **Titre** : "BDH Active Shifter – Enhanced Controls - Information"
- **Version locale du plugin** : Affiche la version actuelle en vert
- **Dernière version disponible** : Charge depuis GitHub (vert si compatible 0.5.x, rouge sinon)
- **Plugin officiel BDH** : Vérifie la présence du plugin officiel et affiche sa version
- **Versions compatibles** : Affiche "0.5.x"
- **Lien GitHub** : Lien cliquable vers le repository GitHub (bleu, souligné)

#### Nouvelle méthode `LoadGitHubInformations()` (lignes ~197-275)
Charge asynchroniquement les informations depuis GitHub API :
1. Récupère la dernière version depuis `https://api.github.com/repos/hugues/bdh-activeshifter-enhancedcontrols/releases/latest`
2. Parse le JSON pour extraire le `tag_name`
3. Vérifie la présence du plugin officiel BDH via le PluginManager
4. Met à jour l'UI sur le thread du Dispatcher de WPF
5. Gère les erreurs gracieusement avec messages informatifs

#### Modification de `GetWPFSettingsControl()` (ligne ~114)
L'onglet "Informations" est ajouté en premier dans le TabControl, suivi par les onglets "Settings" et "Bindings" existants.

### 2. Fichier `BDHEnhancedControls.csproj`

Aucune dépendance externe n'a été ajoutée. Le projet utilise uniquement les APIs standard .NET Framework 4.8.1 déjà disponibles (System.Net.WebClient, System.Threading.Tasks, etc.).

## Caractéristiques de l'onglet

✅ **Version locale** - Affiche immédiatement la version 0.5.5.9
✅ **Version GitHub** - Chargée asynchroniquement sans bloquer l'UI
✅ **Détection du plugin officiel** - Vérifie la présence de User.ActiveShifter.DevicePlugin
✅ **Code couleur** :
   - **Vert** : Version locale ou version GitHub compatible (0.5.x)
   - **Rouge** : Plugin non installé ou version incompatible
   - **Orange** : Chargement en cours ou erreur de récupération
✅ **Lien GitHub cliquable** - Ouvre le repository dans le navigateur par défaut
✅ **Gestion d'erreurs** - Les erreurs réseau n'interrompent pas l'application
✅ **Localisable** - Utilise le système de localisation WoteverLocalization (SLoc)

## Localisation

Les chaînes suivantes peuvent être localisées via le système `SLoc` :
- `BDHEnhancedControls_InformationsTab` = "Informations"
- `BDHEnhancedControls_InformationsTitle` = "BDH Active Shifter – Enhanced Controls - Information"
- `BDHEnhancedControls_LocalVersion` = "Local Plugin Version:"
- `BDHEnhancedControls_LatestVersion` = "Latest Available Version:"
- `BDHEnhancedControls_Loading` = "Loading..."
- `BDHEnhancedControls_OfficialPlugin` = "Official BDH Plugin:"
- `BDHEnhancedControls_Checking` = "Checking..."
- `BDHEnhancedControls_CompatibleVersions` = "Compatible Versions:"
- `BDHEnhancedControls_Repository` = "Repository:"

## Compatibilité

- **Framework** : .NET Framework 4.8.1 (net481)
- **WPF** : Oui
- **SimHub** : Compatible avec versions récentes
- **Dépendances** : Aucune nouvelle dépendance externe

## Notes techniques

1. Les appels GitHub API sont exécutés en arrière-plan via `Task.Run()` pour éviter de bloquer l'UI
2. Le parsing JSON est fait manuellement avec `String.IndexOf()` pour éviter les dépendances externes
3. Les mises à jour de l'UI se font via `Application.Current.Dispatcher.Invoke()` pour thread-safety
4. Les erreurs réseau sont silencieuses - l'interface reste utilisable même si GitHub est inaccessible
5. L'onglet Informations est cliquable dès l'ouverture des paramètres du plugin
6. Le lien GitHub ouvert utilise `System.Diagnostics.Process.Start()` avec `UseShellExecute = true`

## Statut de la build

✅ **BUILD SUCCESSFUL** - Aucune erreur de compilation
