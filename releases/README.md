# BDH External Controls Plugin - Release Package

## 📦 Installation

Télécharger et lancer `BDH-ActiveShifter-EnhancedControls-<version>-Setup.exe` depuis la dernière release.
Sélectionner le dossier contenant `SimHubWPF.exe` : l'installateur ferme SimHub
normalement, installe le compagnon et ses langues, puis relance SimHub. L'onglet
Informations propose ce téléchargement lorsqu'une version plus récente est disponible.
Le bouton **Vérifier les mises à jour** permet de relancer la recherche sans
redémarrer SimHub.

Lors d'une migration depuis BDH External Controls, les anciennes DLL du plugin
et de ses ressources françaises sont supprimées. Les fichiers `.backup`
existants ne sont pas modifiés.
Les anciens réglages et profils sont importés sans supprimer les originaux ;
les nouveaux réglages déjà présents ne sont pas écrasés.

## 📋 Contenu du package

| Fichier | Description |
|---------|-------------|
| `User.BDHEnhancedControls.dll` | Plugin principal |
| `User.BDHEnhancedControls.pdb` | Symboles de débogage |
| `fr/User.BDHEnhancedControls.resources.dll` | Ressources localisées français |
| `Languages/` | Fichiers de langue SimHub |

## ⚙️ Prérequis

- **SimHub 10.0+** (vérifiez votre version)
- **.NET Framework 4.8.1** installé sur la machine qui exécute SimHub
- **BDH Active Shifter Plugin** (ce plugin en dépend)

## ✨ Fonctionnalités

### Effets haptiques automatiques
- En mode dynamique, les conditions déterminent la valeur, ou la valeur de repli si aucune ne correspond.
- À sa désactivation, Off est appliqué sans modifier la valeur de repli.
- **Toggle Dynamic Haptics** bascule le mode automatique, activable uniquement si une condition existe.
- Le switch affiche l'état courant et ne peut être modifié qu'en mode manuel. **Toggle Haptics** inverse la valeur de repli en mode dynamique, ou la valeur du plugin officiel en mode manuel. **Toggle Haptics Value** reste un alias.
- Réassignez les anciens bindings **Toggle Haptics** à **Toggle Dynamic Haptics** s'ils doivent continuer à changer le mode.

### Système de conditions avancé
Pour chaque paramètre (Clutch, Grinding, RPM, etc.):
- **Valeur par défaut** configurable
- **Valeur courante** actualisée automatiquement ; pour les paramètres numériques, le curseur et le champ permettent de la modifier lorsque la mise à jour automatique est désactivée
- **Conditions multiples** avec:
  - Test de condition (formule NCalc)
  - Valeur si condition vraie
  - Activation/désactivation par condition
  - Supprimer des conditions
- La première condition activée qui fournit une valeur valide est mise en évidence ; aucune ligne n'est colorée si la valeur par défaut s'applique.
- Faites glisser la poignée à gauche d'une condition pour modifier son ordre et donc sa priorité.
- Utilisez l'icône de corbeille pour supprimer une condition.

Dépliez un bloc de l'onglet **Paramètres** pour accéder à sa valeur de repli,
ses conditions et ses associations de commandes.
Le bouton à droite ou un double-clic sur le titre déplie ou replie le bloc.
L'état de chaque bloc est restauré au prochain démarrage de SimHub.

L'onglet **Propriétés** affiche les réglages BDH utilisés et les propriétés
exposées par le plugin compagnon, avec leurs valeurs actualisées.
Pour chaque paramètre, les propriétés SimHub sont regroupées sous
`BDHEnhancedControlsPlugin.<Paramètre>` pour la valeur courante, ainsi que
`.Dynamic` et `.Fallback`. Le suffixe `.Current` et le préfixe de propriétés
`BdhExternalControlsPlugin` ne sont plus disponibles : adaptez vos formules et
dashboards aux noms actuels.

## 🔧 Paramètres configurables

| Paramètre | Type | Défaut | Description |
|-----------|------|--------|-------------|
| Clutch Biting Point | Numérique (0-1000) | 0 | Point d'enclenchement du débrayage |
| Grinding Strength | Numérique | 0 | Force du retour en neutre |
| Retention Strength | Numérique | 0 | Force de maintien en neutre |
| Unengaged RPM Strength | Numérique | 0 | Force au débrayage à haut régime |
| Engaged RPM Strength | Numérique | 0 | Force à l'enclenchement |
| Spring Strength | Numérique | 0 | Force du ressort de rappel |
| Haptics | Booléen | Désactivé | Activer/désactiver les retours haptiques |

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
- Vérifiez les conditions et le mode automatique des effets haptiques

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

Pour mettre à jour, télécharger et lancer le nouvel installateur.

## 📄 Licence

Développé comme prototype pour le BDH Active Shifter
