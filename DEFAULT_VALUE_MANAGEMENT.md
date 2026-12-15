# Gestion des Valeurs Par Défaut - Guide Complet

> Document historique : le comportement peut avoir changé. Voir le
> [guide actuel](AUTO_UPDATE_USER_GUIDE.md).

## 📋 Résumé des Changements

Les valeurs par défaut dans le système ConditionalValue sont désormais **complètement gérables** à travers trois interfaces complémentaires :

1. **TextBox** pour saisie directe
2. **Boutons +/-** dans l'UI de configuration
3. **Triggers Increase/Decrease** depuis les contrôles de jeu

---

## 🎯 Comprendre le Modèle

### Structure ConditionalValue

```
ConditionalValue
├── DefaultValue : int (0-1000)
│   └── Utilisé quand aucune condition n'est vraie
├── Conditions : List<Condition>
│   ├── Condition 1 (Enabled, ConditionFormula, ValueFormula)
│   ├── Condition 2 (Enabled, ConditionFormula, ValueFormula)
│   └── ...
└── ErrorReported : bool (interne)
```

### Flux d'Évaluation

```
À chaque frame:
1. Évaluer les conditions dans l'ordre
2. Pour chaque condition ACTIVÉE:
   - Tester la ConditionFormula
   - Si VRAIE → retourner ValueFormula
   - Si FAUSSE → passer à la prochaine
3. Si AUCUNE condition n'est vraie:
   - Retourner DefaultValue
```

**Important:** Les triggers Increase/Decrease modifient **UNIQUEMENT** la `DefaultValue`, pas le plugin en direct.

---

## 💻 Trois Façons de Modifier la Valeur Par Défaut

### 1️⃣ TextBox dans l'UI SimHub

**Location:** Settings → BDH External Controls → [Chaque paramètre]

**Utilisation:**
```
┌─────────────────────────────────────┐
│ Default value                       │
│ Enter default value (0-1000):       │
│ ┌──┐ ┌───────────────┐ ┌──┐        │
│ │-│ │      250      │ │+│        │
│ └──┘ └───────────────┘ └──┘        │
└─────────────────────────────────────┘
```

**Comportement:**
- Tapez une valeur (0-1000)
- Automatiquement clampée à la plage valide
- Mise à jour instantanée
- Si vous tapez "1500" → sera corrigé à "1000"
- Si vous tapez "abc" → sera ignoré (validation)

### 2️⃣ Boutons +/- dans l'UI

**Fonctionnement:**
- Bouton "-" : DefaultValue -= 10
- Bouton "+" : DefaultValue += 10
- La TextBox se met à jour automatiquement

**Exemple:**
```
DefaultValue = 100
Clic "-" → DefaultValue = 90  → TextBox affiche "90"
Clic "+" → DefaultValue = 100 → TextBox affiche "100"
Clic "+" → DefaultValue = 110 → TextBox affiche "110"
```

### 3️⃣ Triggers Increase/Decrease (via Contrôles de Jeu)

**Configuration dans SimHub:**
```
Input Mapping:
├── Steering Wheel Button D-Pad Up
│   └── Action: "Increase Clutch Biting Point"
└── Steering Wheel Button D-Pad Down
    └── Action: "Decrease Clutch Biting Point"
```

**Résultat:**
- Chaque appui augmente/diminue la **DefaultValue** de 10
- Idéal pour ajuster rapidement pendant le jeu
- N'affecte pas l'évaluation des conditions

---

## 🔄 Interactions Entre les Trois Méthodes

### Scénario 1: Ajustement Progressif

```
État initial: DefaultValue = 500

1. User tape "400" dans la TextBox
   → DefaultValue = 400
   → TextBox = "400"

2. User clique le bouton "+"
   → DefaultValue = 410 (400 + 10)
   → TextBox = "410"

3. User appuie sur D-Pad Up (Increase trigger)
   → DefaultValue = 420 (410 + 10)
   → TextBox se met à jour = "420" (prochaine fois que l'UI se rafraîchit)
```

### Scénario 2: Validation des Limites

```
État initial: DefaultValue = 990

1. User clique le bouton "+"
   → DefaultValue = 1000 (990 + 10, clampé à max)
   
2. User tape "2000" dans la TextBox
   → DefaultValue = 1000 (clamped to MaximumSetting)

3. User clique le bouton "-"
   → DefaultValue = 990 (1000 - 10)
```

---

## 🛠️ Détails Techniques

### Méthode AdjustDefaultValue()

```csharp
private void AdjustDefaultValue(string name, int delta)
{
    lock (_hapticsLock)
    {
        ConditionalValue setting = _dynamicSettings.Values[name];
        setting.DefaultValue = Clamp(setting.DefaultValue + delta);
    }
}
```

**Paramètres:**
- `name` : Nom du paramètre (ex: "Clutch Biting Point")
- `delta` : Ajustement (+10 pour increase, -10 pour decrease)

**Garanties:**
- Thread-safe (via `lock`)
- Toujours dans les limites (via `Clamp`)
- Instantané (pas de délai)

### Validation TextBox

```csharp
inputTextBox.TextChanged += (sender, args) =>
{
    if (int.TryParse(inputTextBox.Text, out int value))
    {
        lock (_hapticsLock)
        {
            setting.DefaultValue = Clamp(value);
        }
    }
};
```

**Comportement:**
- Accepte seulement des entiers valides
- Ignore les caractères non-numériques
- Clamp automatique à [0, 1000]
- Pas d'erreur affichée, entrée silencieuse ignorée

### Constantes de Clamp

```csharp
private const int MinimumSetting = 0;
private const int MaximumSetting = 1000;
private const int AdjustmentStep = 10;
```

---

## 📊 Comparaison Avant/Après

| Aspect | Avant | Après |
|--------|-------|-------|
| **Saisie directe** | ❌ Pas possible | ✅ TextBox |
| **Boutons +/-** | ✅ Modifiaient le plugin | ✅ Modifient DefaultValue |
| **Triggers de jeu** | ✅ Modifiaient le plugin | ✅ Modifient DefaultValue |
| **Lien aux conditions** | ❌ Aucun | ✅ DefaultValue utilisé quand conditions fausses |
| **Plage valide** | - | ✅ 0-1000 (auto-clampée) |
| **Validation** | - | ✅ Validation en temps réel |

---

## 🎮 Cas d'Utilisation Réels

### Cas 1: Configuration Fine

```
Paramétre: Clutch Biting Point
Scenario: Trouver la valeur parfaite pour le shifter

Processus:
1. Dans SimHub Settings:
   - Taper "150" dans la TextBox
   - Tester dans le jeu

2. Si besoin d'ajuster (+10):
   - Cliquer le bouton "+"
   - Taper "160"
   - Tester à nouveau

3. Valeur optimale trouvée:
   - DefaultValue = 165
   - Conditions ajustent seulement si nécessaire
```

### Cas 2: Ajustement en Jeu

```
Paramétre: Grinding Strength
Scenario: Affiner le retour haptique pendant la course

Processus:
1. Configuration préalable:
   - DefaultValue = 500
   - Conditions activées pour RPM élevés

2. Pendant le jeu:
   - D-Pad Up → Grinding Strength += 10 (510)
   - D-Pad Up → Grinding Strength += 10 (520)
   - D-Pad Down → Grinding Strength -= 10 (510)
   - Résultat sauvegardé automatiquement
```

### Cas 3: Conditions Complexes

```
Paramètre: Spring Strength
Avec conditions:
├── Condition 1: IF Speed < 50 THEN 100
├── Condition 2: IF Speed 50-100 THEN 300
└── Condition 3: IF Speed > 100 THEN 600

DefaultValue = 200 (utilisé si vitesse non détectable)

Scenario:
- Si capteur de vitesse échoue → utilise DefaultValue = 200
- Sinon → les conditions décident (100, 300, ou 600)
```

---

## ⚠️ Points Importants

### 1. DefaultValue vs Plugin Direct

❌ **AVANT (incorrect):**
```csharp
// Les triggers modifiaient directement le plugin
bdhPlugin.Settings.ClutchBitingPoint = 400;
```

✅ **APRÈS (correct):**
```csharp
// Les triggers modifient seulement la valeur par défaut
_dynamicSettings.Values["Clutch Biting Point"].DefaultValue = 400;
```

### 2. Persistence

La DefaultValue est **sauvegardée automatiquement** via:
```csharp
this.SaveCommonSettings("DynamicSettings", _dynamicSettings);
```

**Moment de la sauvegarde:**
- À la fermeture du plugin (méthode `End()`)
- Les modifications sont persistantes

### 3. Synchronisation avec l'UI

Le TextBox peut ne pas se mettre à jour **immédiatement** si modifié via un trigger de jeu:
```
1. User appuie D-Pad Up (trigger)
2. DefaultValue augmente en mémoire
3. L'UI continue d'afficher l'ancienne valeur
4. À la prochaine mise à jour de l'écran → TextBox se rafraîchit
```

Cela est **normal** et non-problématique.

---

## 🚀 Bonnes Pratiques

### ✅ Faire

1. **Utiliser la TextBox pour les valeurs précises:**
   - Configuration de base
   - Valeurs critiques

2. **Utiliser les boutons +/- pour les ajustements fins:**
   - Différentiel de 10 unités
   - Rapide et intuitif

3. **Utiliser les triggers pour l'ajustement en temps réel:**
   - Pendant les tests/sessions de jeu
   - Affinage rapide

### ❌ Éviter

1. ❌ **Ne pas** taper des valeurs hors-limites
   - Elles seront auto-clampées à [0, 1000]

2. ❌ **Ne pas** confondre DefaultValue et plugin direct
   - DefaultValue = configuration
   - Plugin direct = valeur appliquée au shifter

3. ❌ **Ne pas** désactiver les conditions puis oublier de les réactiver
   - Les conditions sont le cœur du système

---

## 📞 Dépannage

### Q: La TextBox ne met pas à jour?
**A:** C'est normal après un trigger. L'UI se recharge à la prochaine mise à jour. Cliquez dans la zone pour forcer.

### Q: Pourquoi DefaultValue = 2000 devient 1000?
**A:** La valeur est clampée automatiquement à la plage [0, 1000].

### Q: Les triggers augmentent de 10 chaque fois?
**A:** Oui, `AdjustmentStep = 10` est la valeur configurée (voir constantes).

### Q: Perte de données après redémarrage?
**A:** Les valeurs sont sauvegardées en fermeture. Vérifiez que SimHub a fermé proprement.

---

## 🎓 Résumé

```
┌─────────────────────────────────────────────────────────────┐
│          Gestion des Valeurs Par Défaut              │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  🖱️  TextBox (Saisie directe)                              │
│      └─→ Meilleur pour configuration de base               │
│                                                             │
│  🔘 Boutons +/- (Ajustement fin)                           │
│      └─→ Meilleur pour tests progressifs                   │
│                                                             │
│  🎮 Triggers Increase/Decrease (Contrôles de jeu)          │
│      └─→ Meilleur pour ajustement en temps réel            │
│                                                             │
│  → Tous les trois modifient: DefaultValue                   │
│  → Pas de modification directe du plugin                    │
│  → Conditions utilisent DefaultValue si aucune est vraie    │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔗 Voir Aussi

- [CHANGES_SUMMARY.md](./CHANGES_SUMMARY.md) - Résumé complet des changements
- [releases/README.md](./releases/README.md) - Guide d'installation
- [BDHEnhancedControlsPlugin.cs](./BDHEnhancedControlsPlugin.cs) - Code source
