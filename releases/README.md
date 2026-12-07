# BDH External Controls Plugin - Release Package

## 📦 Installation

1. **Extraire le contenu du ZIP** dans votre dossier SimHub plugins:
   ```
   C:\Program Files (x86)\SimHub\Plugins\
   ```

2. **Structure attendue après extraction:**
   ```
   Plugins/
   └── User.BDHExternalControls/
       ├── User.BDHExternalControls.dll
       ├── User.BDHExternalControls.pdb  (optionnel, pour débogage)
       └── fr/
           └── User.BDHExternalControls.resources.dll
   ```

3. **Redémarrer SimHub** pour charger le plugin

## 📋 Contenu du package

| Fichier | Description |
|---------|-------------|
| `User.BDHExternalControls.dll` | Plugin principal (39 KB) |
| `User.BDHExternalControls.pdb` | Symboles de débogage (15 KB) |
| `fr/User.BDHExternalControls.resources.dll` | Ressources localisées français (6.5 KB) |

## ⚙️ Prérequis

- **SimHub 10.0+** (vérifiez votre version)
- **.NET Framework 4.8.1** installé sur la machine qui exécute SimHub
- **BDH Active Shifter Plugin** (ce plugin en dépend)

## ✨ Fonctionnalités

### Global Haptics On/Off
- Paramètre global pour désactiver complètement les haptiques
- Utile lors de problèmes avec le contrôleur

### Système de conditions avancé
Pour chaque paramètre (Clutch, Grinding, RPM, etc.):
- **Valeur par défaut** configurable
- **Valeur courante** en lecture seule, actualisée automatiquement : réglage du plugin BDH (ou indisponible si celui-ci est absent), ou état global pour les haptiques
- **Conditions multiples** avec:
  - Test de condition (formule NCalc)
  - Valeur si condition vraie
  - Activation/désactivation par condition
  - Supprimer des conditions
- La première condition activée qui fournit une valeur valide est mise en évidence ; aucune ligne n'est colorée si la valeur par défaut s'applique.
- Faites glisser la poignée à gauche d'une condition pour modifier son ordre et donc sa priorité.

L'onglet **Commandes** affiche toutes les associations dans des blocs séparés, un par réglage ou commande temporaire.

## 🔧 Paramètres configurables

| Paramètre | Type | Défaut | Description |
|-----------|------|--------|-------------|
| Clutch Biting Point | Numérique (0-1000) | 0 | Point d'enclenchement du débrayage |
| Grinding Strength | Numérique | 0 | Force du retour en neutre |
| Retention Strength | Numérique | 0 | Force de maintien en neutre |
| Unengaged RPM Strength | Numérique | 0 | Force au débrayage à haut régime |
| Engaged RPM Strength | Numérique | 0 | Force à l'enclenchement |
| Spring Strength | Numérique | 0 | Force du ressort de rappel |
| Haptics | Booléen | Activé | Activer/désactiver les retours haptiques |
| Global Haptics Enable | Booléen | Activé | Paramètre global pour les haptiques |

## 📝 Exemple de condition

Désactiver les haptiques au-dessus de 150 km/h:

1. Dans la section **Haptics** → **Conditions**
2. Cliquer **Add condition**
3. Remplir:
   - **Condition test**: `[CurrentVehicleSpeedKmh] > 150`
   - **Value if condition is true**: `false`
4. Cocher **Condition enabled**

Résultat: Les haptiques seront désactivées si la vitesse > 150 km/h

## 🔧 Entrées disponibles en NCalc

Vous pouvez utiliser les variables suivantes dans vos formules:

```
[CurrentVehicleSpeedKmh]       - Vitesse actuelle en km/h
[CurrentVehicleSpeedMph]       - Vitesse actuelle en mph
[CurrentGear]                  - Rapport actuel
[EngineRpm]                    - Régime moteur
[EngineLoad]                   - Charge moteur (0-1)
[Throttle]                     - Position de l'accélérateur (0-1)
[Brake]                        - Pression frein (0-1)
[Clutch]                       - Position débrayage (0-1)
[GameTick]                     - Tick du jeu
[GameRunningTime]              - Temps de jeu en secondes
```

## 🐛 Dépannage

### Le plugin ne se charge pas
- Vérifiez que le fichier `.dll` est dans le bon dossier
- Vérifiez les logs SimHub pour les erreurs de chargement
- Redémarrez SimHub

### Les haptiques ne fonctionnent pas
- Vérifiez que le **BDH Active Shifter Plugin** est installé
- Vérifiez que le contrôleur est connecté
- Vérifiez le paramètre **Global Haptics Enable**

### Les formules donnent des erreurs
- Vérifiez la syntaxe NCalc
- Utilisez uniquement les variables disponibles ci-dessus
- Les conditions doivent retourner `true`/`false` ou `1`/`0`

## 📞 Support

En cas de problème:
1. Vérifiez le fichier `SimHub_Log.txt`
2. Consultez le message d'erreur
3. Ouvrez un issue sur le repository GitHub

## 🔄 Mise à jour

Pour mettre à jour:
1. Télécharger le nouveau package
2. Remplacer les fichiers dans le dossier `Plugins/User.BDHExternalControls/`
3. Redémarrer SimHub

## 📄 Licence

Développé comme prototype pour le BDH Active Shifter
Version: 0.5.5.7+

---

**Version du package:** Voir le nom du fichier ZIP (format: `<commit_hash>_<timestamp>`)
**Dernière mise à jour:** Vérifiez la date de modification du fichier ZIP
