# Résumé des modifications - Système de paramètres amélioré

> Document historique : certaines fonctionnalités décrites ont été supprimées
> ou modifiées. Voir le [guide actuel](README.md).

## Commits effectués

### 1. feat: Add global Haptics On/Off parameter (97dc1c5)
**Description:** Ajout d'un paramètre global pour désactiver complètement les haptiques

**Modifications:**
- Ajout de `_globalHapticsEnabled` boolean (défini à true par défaut)
- Nouvelle section UI: "Global Haptics Enable" avec une case à cocher
- Vérification du paramètre global dans la logique d'évaluation automatique
- Respect du paramètre global dans les fonctions de désactivation/restauration temporaire
- Comportement: Si OFF, les haptiques restent désactivées peu importe la configuration

**Fichier modifié:** BDHEnhancedControlsPlugin.cs

**Impacts:**
- Nouvelles localisations requises: BDHEnhancedControls_GlobalHapticsEnable
- UI: nouvelle section avant la section "Haptics"
- Logique: à chaque évaluation de haptiques, multiplication par `_globalHapticsEnabled`

---

### 2. refactor: Replace DynamicValue with ConditionalValue system (6b6e725)
**Description:** Refactoring complet du système d'évaluation des valeurs automatiques

**Architecture nouvelle:**

#### ConditionalValue (remplace DynamicValue)
```csharp
public sealed class ConditionalValue
{
    public int DefaultValue { get; set; } = 0;
    public bool DefaultBoolean { get; set; } = false;
    public List<Condition> Conditions { get; set; } = new List<Condition>();
    internal bool ErrorReported;
}
```

#### Condition
```csharp
public sealed class Condition
{
    public bool Enabled { get; set; } = true;
    public ExpressionValue ConditionFormula { get; set; };
    public ExpressionValue ValueFormula { get; set; };
    internal bool ErrorReported;
}
```

**Fonctionnement:**
1. Pour chaque setting (Haptics, Spring Strength, etc.)
2. L'utilisateur configure une **valeur par défaut** brute (pas de formule)
3. L'utilisateur peut ajouter des **conditions** (nombre illimité)
4. Chaque condition:
   - Peut être **activée/désactivée** via une case à cocher
   - Contient une **formule de test** (doit retourner true/false)
   - Contient une **formule de valeur** (si la condition est vraie)
5. À l'évaluation:
   - On itère les conditions **dans l'ordre**
   - Pour chaque condition **activée**:
     - On évalue la formule de test
     - Si vraie → on évalue et retourne la formule de valeur
   - Si aucune condition n'est vraie → on retourne la **valeur par défaut**

**Nouvelles méthodes:**
- `EvaluateConditionalNumeric(string name, ConditionalValue setting)` → int
- `EvaluateConditionalBoolean(string name, ConditionalValue setting)` → bool
- `EvaluateConditionTest(string name, Condition condition)` → bool

**Interface utilisateur améliorée:**

#### Section "Default value"
- **Pour les valeurs numériques:**
  - Boutons +/- pour ajuster la valeur par défaut
  - Affichage de la valeur courante
  
- **Pour les booléens:**
  - Case à cocher "Enable by default"

#### Section "Conditions"
- **Ajouter une condition:** Bouton "+ Add condition"
- **Pour chaque condition:**
  - Case "Condition enabled" (on/off)
  - Éditeur de formule: "Condition test (must return true/false)"
  - Éditeur de formule: "Value if condition is true"
  - Bouton "Delete" pour supprimer la condition

**Avantages:**
- Plus flexible: plusieurs conditions au lieu d'une seule formule
- Plus intuitif: valeur par défaut séparée de la logique conditionnelle
- Mieux contrôlé: chaque condition peut être activée/désactivée individuellement
- Plus maintenable: pas de formules complexes imbriquées

**Nouvelles localisations requises:**
- BDHEnhancedControls_DefaultValue
- BDHEnhancedControls_EnableByDefault
- BDHEnhancedControls_Conditions
- BDHEnhancedControls_AddCondition
- BDHEnhancedControls_ConditionEnabled
- BDHEnhancedControls_ConditionTest
- BDHEnhancedControls_ValueFormula
- BDHEnhancedControls_ValueFormulaBool
- BDHEnhancedControls_Delete

**Compatibilité:**
- Classe `DynamicValue` conservée pour compatibilité avec les données sauvegardées
- Les données existantes doivent être converties manuellement (TODO: ajouter une migration)

**Fichier modifié:** BDHEnhancedControlsPlugin.cs

---

## État du projet

✅ **Compilation:** Succès (0 erreurs, 0 avertissements)

✅ **Tests requis:**
- [ ] Vérifier que les valeurs par défaut s'appliquent correctement
- [ ] Tester l'ajout/suppression de conditions
- [ ] Tester l'activation/désactivation de conditions
- [ ] Tester l'ordre d'évaluation des conditions
- [ ] Vérifier que le paramètre global Haptics fonctionne
- [ ] Tester avec des formules NCalc complexes
- [ ] Vérifier que les données sauvegardées se chargent (migration si nécessaire)

---

## Prochaines étapes possibles

1. **Migration des données:** Ajouter une logique pour convertir les `DynamicValue` anciens en `ConditionalValue` lors du chargement
2. **UI persistance:** Sauvegarder l'état de l'interface (conditions étendues/repliées)
3. **Validation:** Ajouter de la validation sur les formules au moment de la saisie
4. **Performance:** Optimiser si l'évaluation devient trop coûteuse avec beaucoup de conditions
5. **Documentation:** Créer une documentation utilisateur pour expliquer le système de conditions
