# Test - Onglet "Informations"

## Checklist de vérification

### ✅ Affichage de base
- [ ] L'onglet "Informations" est le premier onglet (avant "Settings")
- [ ] L'onglet a un titre "BDH Active Shifter – Enhanced Controls - Information"
- [ ] Les 5 sections sont visibles :
  - [ ] Local Plugin Version
  - [ ] Latest Available Version
  - [ ] Official BDH Plugin
  - [ ] Compatible Versions
  - [ ] Repository

### ✅ Contenu statique (immediate)
- [ ] Version locale affiche "0.5.5.9" en vert
- [ ] Compatible Versions affiche "0.5.x"
- [ ] Repository affiche "https://github.com/hugues/bdh-activeshifter-enhancedcontrols"
- [ ] Repository affiche en bleu avec soulignage

### ✅ Contenu asynchrone (chargement)
- [ ] Latest Available Version affiche d'abord "Loading..." en orange
- [ ] Official BDH Plugin affiche d'abord "Checking..." 
- [ ] Après 1-3 secondes, les valeurs réelles s'affichent
- [ ] Pas de blocage de l'UI pendant le chargement

### ✅ Vérifications de version
**Si plugin BDH est installé:**
- [ ] Official BDH Plugin affiche "Installed - Version: X.Y.Z" en vert
- [ ] La version affichée correspond à celle du plugin officiel

**Si plugin BDH n'est pas installé:**
- [ ] Official BDH Plugin affiche "Not installed" en rouge

### ✅ Vérification GitHub
**Si connexion Internet OK:**
- [ ] Latest Available Version affiche une version (ex: "0.5.5.9")
- [ ] Si version = "0.5.x" → affichage en vert ✅
- [ ] Si version ≠ "0.5.x" → affichage en rouge ⚠️

**Si GitHub inaccessible (ou timeout):**
- [ ] Latest Available Version affiche "Unable to fetch" en orange
- [ ] Pas d'erreur dans les logs
- [ ] Les autres sections continuent de fonctionner

### ✅ Interactions utilisateur
- [ ] Clic sur le lien Repository ouvre le navigateur
- [ ] URL ouverte = https://github.com/hugues/bdh-activeshifter-enhancedcontrols
- [ ] Les textes sont lisibles (contraste suffisant)
- [ ] Le texte peut être sélectionné

### ✅ Localisation
- [ ] Tous les labels peuvent être traduits via SLoc
- [ ] Les valeurs restent visibles dans toutes les langues
- [ ] Pas de débordement de texte

---

## Scénarios de test

### Scénario 1 : Test normal (plugin BDH installé, Internet OK)
```
Étapes:
1. Lancer SimHub
2. Ouvrir les paramètres du plugin BDH Active Shifter – Enhanced Controls
3. Cliquer sur "Informations"

Résultats attendus:
✓ Version locale: 0.5.5.9 (vert)
✓ Après 1-2 sec: Latest = version récente (vert si 0.5.x)
✓ Official plugin: Installed - Version: ... (vert)
✓ Compatible: 0.5.x
✓ Lien GitHub cliquable
```

### Scénario 2 : Test sans Internet
```
Étapes:
1. Désactiver la connexion réseau
2. Lancer SimHub
3. Ouvrir les paramètres du plugin
4. Cliquer sur "Informations"

Résultats attendus:
✓ Version locale: 0.5.5.9 (vert)
✓ Après 1-2 sec: Latest = "Unable to fetch" (orange)
✓ Official plugin: détecte correctement l'état local
✓ Compatible: 0.5.x
✓ Pas d'erreur en log
```

### Scénario 3 : Test sans plugin BDH officiel
```
Étapes:
1. Désinstaller/renommer le plugin BDH officiel
2. Lancer SimHub
3. Ouvrir les paramètres du plugin
4. Cliquer sur "Informations"

Résultats attendus:
✓ Version locale: 0.5.5.9 (vert)
✓ Latest: charge correctement depuis GitHub
✓ Official plugin: "Not installed" (rouge)
✓ Pas d'erreur
```

### Scénario 4 : Navigation entre onglets
```
Étapes:
1. Ouvrir les paramètres du plugin
2. Cliquer sur "Informations"
3. Cliquer sur "Settings"
4. Cliquer à nouveau sur "Informations"

Résultats attendus:
✓ Les valeurs persistent correctement
✓ Pas de rechargement inutile depuis GitHub
✓ Interface réactive
```

### Scénario 5 : Fermeture rapide
```
Étapes:
1. Ouvrir les paramètres du plugin
2. Cliquer sur "Informations"
3. Fermer les paramètres dans les 1-2 secondes

Résultats attendus:
✓ Pas d'erreur en log
✓ Pas d'exception
✓ Le chargement s'arrête correctement
```

---

## Vérification en log

Les fichiers à consulter:
- SimHub Logs: `C:\Program Files (x86)\SimHub\Logs\`
- Plugin Logs: (selon configuration SimHub)

À vérifier:
- ✅ Aucune erreur "NullReferenceException"
- ✅ Aucun "TimeoutException"
- ✅ Aucun "WebException"
- ✅ Aucun appel API bloqué

---

## Critères d'acceptance

| # | Critère | Status |
|---|---------|--------|
| 1 | Onglet affiche tous les éléments | ☐ |
| 2 | Version locale correcte | ☐ |
| 3 | Chargement GitHub fonctionne | ☐ |
| 4 | Détection plugin BDH OK | ☐ |
| 5 | Lien GitHub cliquable | ☐ |
| 6 | Pas de crash/erreur | ☐ |
| 7 | Pas de blocage UI | ☐ |
| 8 | Gestion d'erreur gracieuse | ☐ |
| 9 | Localisation possible | ☐ |
| 10 | Texte lisible | ☐ |

**Status global** : ☐ ✅ PASS | ☐ ⚠️ WARNINGS | ☐ ❌ FAIL

---

## Notes pour testeurs

### Outils utiles
- **Chrome DevTools** : Pour vérifier l'API GitHub (Network tab)
- **Wireshark** : Pour analyser le trafic réseau si besoins
- **Windows Event Viewer** : Pour les erreurs système
- **Process Monitor** : Pour tracer les accès fichiers/réseau

### Points d'intérêt
1. **Timing** : Mesurer le délai de chargement GitHub (< 3 sec idéalement)
2. **Mémoire** : Vérifier qu'il n'y a pas de fuite (Task.Run s'arrête bien)
3. **Réseau** : Une seule requête à GitHub par ouverture d'onglet
4. **UI Thread** : Tous les mises à jour via Dispatcher

### Configuration de test recommandée
- **Framework** : .NET 4.8.1
- **WPF** : Activé
- **Internet** : 1 Mbps+ (normal, pas de limitation)
- **SimHub** : Version récente (0.11.5+)
- **Plugins requis** : BDH Plugin officiel (pour test 1)

---

**Dernière mise à jour** : 2026-12-08  
**Testeur** : À remplir
**Résultat** : À remplir
