// ShadowBloodline: adds a Shadow bloodline for the Bloodrager (Pathfinder: Wrath of the Righteous).
// Based on the PF1 Shadow bloodrager bloodline (Blood of Shadows), with the light-level rules dropped.
// Built on TabletopTweaks-Core's BloodlineTools so Mixed Blood, Primalist and the mythic Second Bloodline see it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Classes.Prerequisites;
using Kingmaker.Blueprints.Classes.Selection;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.Localization;
using Kingmaker.PubSubSystem;
using Kingmaker.ResourceLinks;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Mechanics.Components;
using TabletopTweaks.Core.Utilities;
using UnityModManagerNet;

#pragma warning disable 618
[assembly: System.Security.Permissions.SecurityPermission(System.Security.Permissions.SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore 618
[module: System.Security.UnverifiableCode]

namespace ShadowBloodline {
    public static class Main {
        internal static UnityModManager.ModEntry.ModLogger Log;
        static bool Load(UnityModManager.ModEntry entry) {
            Log = entry.Logger;
            new Harmony(entry.Info.Id).PatchAll(Assembly.GetExecutingAssembly());
            return true;
        }
    }

    // Cold damage equal to the weapon's critical multiplier on melee attacks (Strength of Shadows).
    [TypeId("6b1f0c3e9d2a4f7e8c5b1a0d3e7f9c21")]
    public class ShadowColdDamageByCritMultiplier : UnitFactComponentDelegate, IInitiatorRulebookHandler<RuleCalculateWeaponStats> {
        public void OnEventAboutToTrigger(RuleCalculateWeaponStats evt) { }
        public void OnEventDidTrigger(RuleCalculateWeaponStats evt) {
            var weapon = evt.Weapon;
            if (weapon == null || !weapon.Blueprint.IsMelee) return;
            int mult = Math.Max(2, evt.CriticalMultiplier);
            evt.DamageDescription.Add(new DamageDescription {
                TypeDescription = new DamageTypeDescription { Type = DamageType.Energy, Energy = DamageEnergyType.Cold },
                Dice = DiceFormula.Zero,
                Bonus = mult,
                SourceFact = Fact
            });
        }
    }

    [HarmonyPatch(typeof(LocalizationManager), "OnLocaleChanged")]
    static class Locale_Patch {
        static void Postfix() { Strings.Push(); }
    }

    [HarmonyPatch]
    static class LoadPack_Patch {
        static IEnumerable<MethodBase> TargetMethods() =>
            typeof(LocalizationManager).GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(m => (m.Name == "LoadPack" || m.Name == "LoadBinPack") && m.ReturnType == typeof(LocalizationPack)).Cast<MethodBase>();
        static void Postfix(LocalizationPack __result) { Strings.PushTo(__result); }
    }

    static class Strings {
        static readonly Dictionary<string, string> all = new Dictionary<string, string>();
        public static LocalizedString Make(string id, string text) {
            var key = Guids.For("str." + id).ToString();
            all[key] = text;
            LocalizationManager.CurrentPack?.PutString(key, text);
            return new LocalizedString { Key = key };
        }
        public static void Push() { PushTo(LocalizationManager.CurrentPack); }
        public static void PushTo(LocalizationPack pack) {
            if (pack == null) return;
            foreach (var kv in all) pack.PutString(kv.Key, kv.Value);
        }
    }

    static class Guids {
        // Stable GUIDs derived from names, so saves keep resolving the same blueprints.
        public static Guid For(string name) {
            using (var md5 = MD5.Create()) {
                var b = md5.ComputeHash(Encoding.UTF8.GetBytes("ShadowBloodline/" + name));
                return new Guid(b);
            }
        }
    }

    [HarmonyPatch(typeof(BlueprintsCache), "Init")]
    [HarmonyAfter("TabletopTweaks-Base", "TabletopTweaks-Core", "CharacterOptionsPlus")]
    static class Init_Patch {
        static bool done;
        [HarmonyPriority(Priority.Last)]
        static void Postfix() {
            if (done) return;
            done = true;
            try { Builder.Build(); Main.Log.Log("Shadow bloodline added."); }
            catch (Exception e) { Main.Log.LogException(e); }
        }
    }

    static class Builder {
        static T Get<T>(string guid) where T : BlueprintScriptableObject => ResourcesLibrary.TryGetBlueprint<T>(BlueprintGuid.Parse(guid));

        static T Make<T>(string name, Action<T> init) where T : SimpleBlueprint, new() {
            var guid = new BlueprintGuid(Guids.For(name));
            var bp = new T { name = name, AssetGuid = guid };
            if (bp is BlueprintScriptableObject so) so.ComponentsArray = new BlueprintComponent[0];
            if (bp is BlueprintBuff buff) { buff.FxOnStart = new PrefabLink(); buff.FxOnRemove = new PrefabLink(); buff.IsClassFeature = true; }
            if (bp is BlueprintFeature f) f.IsClassFeature = true;
            ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(guid, bp);
            bp.OnEnable();
            init?.Invoke(bp);
            return bp;
        }
        static void Name(BlueprintUnitFact bp, string name, string desc) {
            bp.m_DisplayName = Strings.Make(bp.name + ".name", name);
            bp.m_Description = Strings.Make(bp.name + ".desc", desc);
            bp.m_DescriptionShort = new LocalizedString();
        }
        static void Copy(BlueprintUnitFact bp, BlueprintUnitFact from) {
            bp.m_DisplayName = from.m_DisplayName;
            bp.m_Description = from.m_Description;
            bp.m_DescriptionShort = new LocalizedString();
            bp.m_Icon = from.m_Icon;
        }
        static BlueprintBuff HiddenBuff(string name, BlueprintFeature parent, Action<BlueprintBuff> init) =>
            Make<BlueprintBuff>(name, bp => { Copy(bp, parent); bp.m_Flags = BlueprintBuff.Flags.HiddenInUi; init(bp); });

        static void OnLevel(BlueprintFeature bp, BlueprintCharacterClassReference cls, int lvl, BlueprintFeature feat) {
            bp.AddComponent<AddFeatureOnClassLevel>(c => {
                c.m_Class = cls; c.Level = lvl; c.m_Feature = feat.ToReference<BlueprintFeatureReference>();
                c.m_AdditionalClasses = new BlueprintCharacterClassReference[0]; c.m_Archetypes = new BlueprintArchetypeReference[0];
            });
        }
        const string Bloodrager = "d77e67a814d686842802c9cfd8ef8499";
        const string Greenrager = "5648585af75596f4a9fa3ae385127f57";
        const string StandardRageBuff = "5eac31e457999334b98f98b60fc73b2f";
        const string BonusSpellText = "At 7th, 10th, 13th, and 16th levels, a bloodrager learns an additional spell derived from his bloodline.";

        public static void Build() {
            var bloodragerClass = Get<BlueprintCharacterClass>(Bloodrager).ToReference<BlueprintCharacterClassReference>();
            var greenrager = Get<BlueprintArchetype>(Greenrager).ToReference<BlueprintArchetypeReference>();
            var rageBuff = Get<BlueprintBuff>(StandardRageBuff);

            var rayOfEnfeeblement = Get<BlueprintAbility>("450af0402422b0b4980d9c2175869612");
            var seeInvisibility = Get<BlueprintAbility>("30e5dc243f937fc4b95d2f8f4e1b7ff3");
            var displacement = Get<BlueprintAbility>("903092f6488f9ce45a80943923576ab3");
            var shadowConjuration = Get<BlueprintAbility>("caac251ca7601324bbe000372a0a1005");
            var blur = Get<BlueprintAbility>("14ec7a4e52e90fa47a4c8d63c69fd5c1");
            var keenSenses = Get<BlueprintFeature>("9c747d24f6321f744aa1bb4bd343880d");
            var dimensionStrike = Get<BlueprintAbility>("cf7c4eaa2b47d7242b2c734df567cefb");
            var dimensionStrikeBuff = Get<BlueprintBuff>("c25e4bf29c7baa24aa1d6f630a6c1fc3");
            var travelHop = Get<BlueprintAbility>("867e6fd88d089c442be7cdd49f05a88e");
            var blindsense = Get<BlueprintFeature>("bb19b581f5a47b44abfe00164f1fcade");
            var bloodlineRequisite = Get<BlueprintFeature>("e2cfd3cedf7c40088b25aa82d6db3c77"); // TTT-Base, may be null

            // Bonus feats. Quick Draw comes from TTT-Base; Step Up does not exist, Dodge stands in.
            var featGuids = new[] {
                "4e219f5894ad0ea4daa0699e28c37b1d", // Blind-Fight
                "0f8939ae6f220984e8fb568abbdfba95", // Combat Reflexes
                "797f25d709f559546b29e7bcb181cc74", // Improved Initiative
                "15e7da6645a7f3d41bdad7c8c4b9de1e", // Lightning Reflexes
                "b7b65e5422784145859031fa48b785e9", // Quick Draw (TTT-Base)
                "97e216dbb46ae3c4faef90cf6bbe6fd5", // Dodge (for Step Up)
            };
            var feats = featGuids.Select(g => Get<BlueprintFeature>(g)).Where(f => f != null).ToArray();
            bool hasQuickDraw = feats.Any(f => f.AssetGuid.ToString().Replace("-", "") == "b7b65e5422784145859031fa48b785e9");
            if (!hasQuickDraw) {
                var ibf = Get<BlueprintFeature>("4f1a78b02ac71bd4fa7d6e011d6f8ce0"); // Improved Blind-Fight
                if (ibf != null) feats = feats.Append(ibf).ToArray();
            }
            string featText = "Bonus Feats: Blind-Fight, Combat Reflexes, Improved Initiative, Lightning Reflexes, "
                + (hasQuickDraw ? "Quick Draw" : "Improved Blind-Fight") + ", Dodge.";
            const string spellText = "Bonus Spells: Ray of Enfeeblement (7th), See Invisibility (10th), Displacement (13th), Shadow Conjuration (16th).";
            const string flavor = "Because of your heritage, you can move and see through shadows as if you are part of them. Your fury absorbs light, warmth, and strength.";

            // L1 Shadow Vision: Keen Senses-style sharpened senses (WotR models darkvision as a Perception bonus).
            BlueprintFeature shadowVision10 = Make<BlueprintFeature>("ShadowBloodragerShadowVision10", bp => {
                Name(bp, "Shadow Vision", "At 10th level, your Shadow Vision bonus on Perception checks increases to +4.");
                bp.m_Icon = keenSenses.m_Icon;
                bp.HideInUI = true; bp.HideInCharacterSheetAndLevelUp = true;
                bp.AddComponent<AddStatBonus>(c => { c.Descriptor = ModifierDescriptor.UntypedStackable; c.Stat = StatType.SkillPerception; c.Value = 2; });
            });
            var shadowVision = Make<BlueprintFeature>("ShadowBloodragerShadowVision", bp => {
                Name(bp, "Shadow Vision", "At 1st level, your eyes pierce shadow: you gain a +2 bonus on Perception checks, as with darkvision. At 10th level, this bonus increases to +4.");
                bp.m_Icon = keenSenses.m_Icon;
                bp.AddComponent<AddStatBonus>(c => { c.Descriptor = ModifierDescriptor.UntypedStackable; c.Stat = StatType.SkillPerception; c.Value = 2; });
                bp.AddComponent<AddFeatureOnClassLevel>(c => {
                    c.m_Class = bloodragerClass; c.Level = 10; c.m_Feature = shadowVision10.ToReference<BlueprintFeatureReference>();
                    c.m_AdditionalClasses = new BlueprintCharacterClassReference[0]; c.m_Archetypes = new BlueprintArchetypeReference[0];
                });
            });

            // L4 Shades of Rage: 20% concealment while bloodraging.
            var shadesOfRage = Make<BlueprintFeature>("ShadowBloodragerShadesOfRage", bp => {
                Name(bp, "Shades of Rage", "At 4th level, shadows cling to you while you bloodrage, granting you 20% concealment.");
                bp.m_Icon = blur.m_Icon;
            });
            var shadesOfRageBuff = HiddenBuff("ShadowBloodragerShadesOfRageBuff", shadesOfRage, bp => {
                bp.AddComponent<AddConcealment>(c => {
                    c.Descriptor = ConcealmentDescriptor.Blur; c.Concealment = Concealment.Partial;
                    c.RangeType = WeaponRangeType.Melee; c.DistanceGreater = new Kingmaker.Utility.Feet(0);
                });
            });

            // L8 Strength of Shadows: cold resistance 10 (20 at 13th, immunity at 18th), melee attacks deal cold damage equal to the critical multiplier.
            var sos13 = Make<BlueprintFeature>("ShadowBloodragerStrengthOfShadows13", bp => {
                Name(bp, "Strength of Shadows", "At 13th level, your cold resistance from Strength of Shadows increases to 20.");
                bp.HideInUI = true; bp.HideInCharacterSheetAndLevelUp = true;
            });
            var sos18 = Make<BlueprintFeature>("ShadowBloodragerStrengthOfShadows18", bp => {
                Name(bp, "Strength of Shadows", "At 18th level, you become immune to cold damage while bloodraging.");
                bp.HideInUI = true; bp.HideInCharacterSheetAndLevelUp = true;
            });
            var strengthOfShadows = Make<BlueprintFeature>("ShadowBloodragerStrengthOfShadows", bp => {
                Name(bp, "Strength of Shadows", "At 8th level, while bloodraging you gain cold resistance 10, and your melee attacks deal additional cold damage equal to the critical multiplier of the weapon you use. At 13th level, your cold resistance increases to 20. At 18th level, you become immune to cold damage.");
                bp.m_Icon = shadowConjuration.m_Icon;
                OnLevel(bp, bloodragerClass, 13, sos13); OnLevel(bp, bloodragerClass, 18, sos18);
            });
            sos13.m_Icon = sos18.m_Icon = strengthOfShadows.m_Icon;
            var sosBuff = HiddenBuff("ShadowBloodragerStrengthOfShadowsBuff", strengthOfShadows, bp => {
                bp.AddComponent<AddDamageResistanceEnergy>(c => { c.Type = DamageEnergyType.Cold; c.Value = 10; });
                bp.AddComponent<ShadowColdDamageByCritMultiplier>();
            });
            var sos13Buff = HiddenBuff("ShadowBloodragerStrengthOfShadows13Buff", sos13, bp => {
                bp.AddComponent<AddDamageResistanceEnergy>(c => { c.Type = DamageEnergyType.Cold; c.Value = 20; });
            });
            var sos18Buff = HiddenBuff("ShadowBloodragerStrengthOfShadows18Buff", sos18, bp => {
                bp.AddComponent<AddEnergyDamageImmunity>(c => { c.EnergyType = DamageEnergyType.Cold; });
            });

            // L12 Strike Through Shadow: Dimension Strike–style touch attacks, 1/day (+1 at 15th and 18th).
            var stsResource = Make<BlueprintAbilityResource>("ShadowBloodragerStrikeThroughShadowResource", bp => {
                bp.m_MaxAmount = new BlueprintAbilityResource.Amount {
                    BaseValue = 1,
                    m_Class = new BlueprintCharacterClassReference[0], m_ClassDiv = new BlueprintCharacterClassReference[0],
                    m_Archetypes = new BlueprintArchetypeReference[0], m_ArchetypesDiv = new BlueprintArchetypeReference[0]
                };
            });
            var stsBuff = Make<BlueprintBuff>("ShadowBloodragerStrikeThroughShadowBuff", bp => {
                Name(bp, "Strike Through Shadow", "Your melee attacks this round move through the target's shadow and are resolved against its touch AC.");
                bp.m_Icon = dimensionStrikeBuff.m_Icon;
                bp.Stacking = StackingType.Replace;
                bp.Frequency = DurationRate.Rounds;
                bp.AddComponent<AttackTypeChange>(c => { c.NeedsWeapon = true; c.OriginalType = AttackType.Melee; c.NewType = AttackType.Touch; });
            });
            var stsAbility = Make<BlueprintAbility>("ShadowBloodragerStrikeThroughShadowAbility", bp => {
                Name(bp, "Strike Through Shadow", "At 12th level, as a swift action while bloodraging, your melee attacks until the end of the round move through the target's shadow and strike from below or inside its armor; resolve them against the target's touch AC. You can use this ability once per day, plus one additional time per day at 15th and 18th levels.");
                bp.m_Icon = dimensionStrike.m_Icon;
                bp.Type = AbilityType.Supernatural;
                bp.Range = AbilityRange.Personal;
                bp.CanTargetSelf = true;
                bp.ActionType = Kingmaker.UnitLogic.Commands.Base.UnitCommand.CommandType.Swift;
                bp.Animation = dimensionStrike.Animation;
                bp.AnimationStyle = dimensionStrike.AnimationStyle;
                bp.ResourceAssetIds = dimensionStrike.ResourceAssetIds;
                bp.LocalizedDuration = Strings.Make("ShadowBloodragerStrikeThroughShadowAbility.dur", "1 round");
                bp.LocalizedSavingThrow = new LocalizedString();
                bp.AddComponent<AbilityEffectRunAction>(c => {
                    c.Actions = new ActionList { Actions = new GameAction[] { new ContextActionApplyBuff {
                        m_Buff = stsBuff.ToReference<BlueprintBuffReference>(),
                        DurationValue = new ContextDurationValue { Rate = DurationRate.Rounds, DiceType = Kingmaker.RuleSystem.DiceType.Zero, DiceCountValue = 0, BonusValue = 1, m_IsExtendable = true },
                        AsChild = true
                    } } };
                });
                bp.AddComponent<AbilityResourceLogic>(c => { c.m_RequiredResource = stsResource.ToReference<BlueprintAbilityResourceReference>(); c.m_IsSpendResource = true; c.Amount = 1; });
            });
            rageBuff.ApplyBloodrageRestriction(stsAbility);
            Func<int, BlueprintFeature> StsExtra = lvl => Make<BlueprintFeature>("ShadowBloodragerStrikeThroughShadow" + lvl, bp => {
                Name(bp, "Strike Through Shadow", $"At {lvl}th level, you can use Strike Through Shadow one additional time per day.");
                bp.m_Icon = dimensionStrike.m_Icon;
                bp.HideInUI = true; bp.HideInCharacterSheetAndLevelUp = true;
                bp.AddComponent<IncreaseResourceAmount>(c => { c.m_Resource = stsResource.ToReference<BlueprintAbilityResourceReference>(); c.Value = 1; });
            });
            var sts15 = StsExtra(15); var sts18 = StsExtra(18);
            var strikeThroughShadow = Make<BlueprintFeature>("ShadowBloodragerStrikeThroughShadow", bp => {
                Copy(bp, stsAbility);
                bp.AddComponent<AddAbilityResources>(c => { c.m_Resource = stsResource.ToReference<BlueprintAbilityResourceReference>(); c.RestoreAmount = true; });
                bp.AddComponent<AddFacts>(c => { c.m_Facts = new[] { stsAbility.ToReference<BlueprintUnitFactReference>() }; });
                OnLevel(bp, bloodragerClass, 15, sts15); OnLevel(bp, bloodragerClass, 18, sts18);
            });

            // L16 Shadow Door: the Travel domain's Dimensional Hop, paid for by bloodrager level.
            var doorResource = Make<BlueprintAbilityResource>("ShadowBloodragerShadowDoorResource", bp => {
                bp.m_MaxAmount = new BlueprintAbilityResource.Amount {
                    BaseValue = 0, IncreasedByLevel = true, LevelIncrease = 1,
                    m_Class = new[] { bloodragerClass }, m_ClassDiv = new BlueprintCharacterClassReference[0],
                    m_Archetypes = new BlueprintArchetypeReference[0], m_ArchetypesDiv = new BlueprintArchetypeReference[0]
                };
                bp.m_Max = 20; bp.m_UseMax = false;
            });
            var doorAbility = Make<BlueprintAbility>("ShadowBloodragerShadowDoorAbility", bp => {
                Name(bp, "Shadow Door", "At 16th level, while bloodraging you can step through shadows as a move action, teleporting up to 10 feet per bloodrager level per day. This teleportation must be used in 5-foot increments and does not provoke attacks of opportunity.");
                bp.m_Icon = travelHop.m_Icon;
                bp.Type = AbilityType.Supernatural;
                bp.Range = travelHop.Range;
                bp.CanTargetPoint = true; bp.CanTargetSelf = true;
                bp.ShouldTurnToTarget = true;
                bp.ActionType = travelHop.ActionType;
                bp.Animation = travelHop.Animation;
                bp.AnimationStyle = travelHop.AnimationStyle;
                bp.LocalizedDuration = new LocalizedString();
                bp.LocalizedSavingThrow = new LocalizedString();
                bp.ResourceAssetIds = travelHop.ResourceAssetIds;
                foreach (var c in travelHop.ComponentsArray) {
                    if (c is AbilityResourceLogic) continue;
                    var copy = (BlueprintComponent)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(c, null);
                    copy.name = "$" + c.GetType().Name + "$" + Guids.For("door." + c.name).ToString();
                    bp.AddComponent(copy);
                }
                bp.AddComponent<AbilityResourceLogic>(c => { c.m_RequiredResource = doorResource.ToReference<BlueprintAbilityResourceReference>(); c.m_IsSpendResource = true; c.Amount = 1; });
            });
            rageBuff.ApplyBloodrageRestriction(doorAbility);
            var shadowDoor = Make<BlueprintFeature>("ShadowBloodragerShadowDoor", bp => {
                Copy(bp, doorAbility);
                bp.AddComponent<AddAbilityResources>(c => { c.m_Resource = doorResource.ToReference<BlueprintAbilityResourceReference>(); c.RestoreAmount = true; });
                bp.AddComponent<AddFacts>(c => { c.m_Facts = new[] { doorAbility.ToReference<BlueprintUnitFactReference>() }; });
            });

            // L20 Shadow Warrior: permanent blindsense 30 ft and immunity to blindness and dazzle.
            var shadowWarrior = Make<BlueprintFeature>("ShadowBloodragerShadowWarrior", bp => {
                Name(bp, "Shadow Warrior", "At 20th level, you become shadow and fury personified. You gain blindsense with a range of 30 feet and immunity to blindness and dazzling effects. You have these benefits constantly, even while not bloodraging.");
                bp.m_Icon = blindsense.m_Icon;
                bp.AddComponent<Blindsense>(c => { c.Range = new Kingmaker.Utility.Feet(30); c.Blindsight = false; });
                bp.AddComponent<AddConditionImmunity>(c => c.Condition = UnitCondition.Blindness);
                bp.AddComponent<AddConditionImmunity>(c => c.Condition = UnitCondition.Dazzled);
                bp.AddComponent<SpellImmunityToSpellDescriptor>(c => c.Descriptor = SpellDescriptor.Blindness);
                bp.AddComponent<BuffDescriptorImmunity>(c => c.Descriptor = SpellDescriptor.Blindness);
            });

            // Bonus feats.
            var featSelection = Make<BlueprintFeatureSelection>("ShadowBloodragerFeatSelection", bp => {
                Name(bp, "Bonus Feats", featText);
                bp.Ranks = 1; bp.HideNotAvailibleInUI = true;
                bp.m_Features = feats.Select(f => f.ToReference<BlueprintFeatureReference>()).ToArray();
                bp.m_AllFeatures = bp.m_Features;
            });
            var featSelectionGreenrager = Make<BlueprintFeatureSelection>("ShadowBloodragerFeatSelectionGreenrager", bp => {
                bp.m_DisplayName = featSelection.m_DisplayName; bp.m_Description = featSelection.m_Description; bp.m_DescriptionShort = new LocalizedString();
                bp.Ranks = 1; bp.HideNotAvailibleInUI = true;
                bp.m_Features = featSelection.m_Features;
                bp.m_AllFeatures = bp.m_Features;
                bp.AddComponent<PrerequisiteNoArchetype>(c => { c.HideInUI = true; c.m_CharacterClass = bloodragerClass; c.m_Archetype = greenrager; });
            });

            // Bonus spells (WotR lacks Darkvision and Deeper Darkness).
            Func<int, BlueprintAbility, int, BlueprintFeature> Spell = (lvl, spell, spellLevel) => Make<BlueprintFeature>("ShadowBloodragerSpell" + lvl, bp => {
                bp.m_DisplayName = Strings.Make(bp.name + ".name", "Bonus Spell — " + spell.Name);
                bp.m_Description = Strings.Make("ShadowBloodragerSpell.desc", BonusSpellText);
                bp.m_DescriptionShort = new LocalizedString();
                bp.m_Icon = spell.m_Icon;
                bp.AddComponent<AddKnownSpell>(c => { c.m_CharacterClass = bloodragerClass; c.m_Spell = spell.ToReference<BlueprintAbilityReference>(); c.SpellLevel = spellLevel; });
            });
            var spell7 = Spell(7, rayOfEnfeeblement, 1);
            var spell10 = Spell(10, seeInvisibility, 2);
            var spell13 = Spell(13, displacement, 3);
            var spell16 = Spell(16, shadowConjuration, 4);

            var requisite = Make<BlueprintFeature>("ShadowBloodlineRequisiteFeature", bp => {
                Name(bp, "Shadow Bloodline", "Shadow Bloodline Requisite Feature");
                bp.HideInUI = true; bp.HideInCharacterSheetAndLevelUp = true; bp.Ranks = 1;
            });

            Func<LevelEntry[]> Entries = () => {
                var l1 = new List<BlueprintFeatureBase> { shadowVision, requisite };
                if (bloodlineRequisite != null) l1.Add(bloodlineRequisite);
                return new[] {
                    Helpers.CreateLevelEntry(1, l1.ToArray()),
                    Helpers.CreateLevelEntry(4, shadesOfRage),
                    Helpers.CreateLevelEntry(6, featSelectionGreenrager),
                    Helpers.CreateLevelEntry(7, spell7),
                    Helpers.CreateLevelEntry(8, strengthOfShadows),
                    Helpers.CreateLevelEntry(9, featSelectionGreenrager),
                    Helpers.CreateLevelEntry(10, spell10),
                    Helpers.CreateLevelEntry(12, featSelection, strikeThroughShadow),
                    Helpers.CreateLevelEntry(13, spell13),
                    Helpers.CreateLevelEntry(15, featSelection),
                    Helpers.CreateLevelEntry(16, shadowDoor, spell16),
                    Helpers.CreateLevelEntry(18, featSelection),
                    Helpers.CreateLevelEntry(20, shadowWarrior),
                };
            };
            Action<BlueprintProgression> Core = bp => {
                Name(bp, "Shadow", flavor + "\n" + featText + "\n" + spellText);
                bp.m_Icon = shadowConjuration.m_Icon;
                bp.m_Classes = new[] { new BlueprintProgression.ClassWithLevel { m_Class = bloodragerClass } };
                bp.m_Archetypes = new BlueprintProgression.ArchetypeWithLevel[0];
                bp.m_AlternateProgressionClasses = new BlueprintProgression.ClassWithLevel[0];
                bp.Groups = new[] { FeatureGroup.BloodragerBloodline };
                bp.Ranks = 1;
                bp.GiveFeaturesForPreviousLevels = true;
                bp.LevelEntries = Entries();
                bp.UIGroups = new[] {
                    Helpers.CreateUIGroup(featSelection, featSelectionGreenrager),
                    Helpers.CreateUIGroup(spell7, spell10, spell13, spell16)
                };
            };
            var bloodline = Make<BlueprintProgression>("BloodragerShadowBloodline", bp => {
                Core(bp);
                if (bloodlineRequisite != null) {
                    bp.AddPrerequisite<PrerequisiteNoFeature>(c => { c.Group = Prerequisite.GroupType.Any; c.m_Feature = bloodlineRequisite.ToReference<BlueprintFeatureReference>(); });
                    bp.AddPrerequisite<PrerequisiteFeature>(c => { c.Group = Prerequisite.GroupType.Any; c.m_Feature = requisite.ToReference<BlueprintFeatureReference>(); });
                }
            });
            var secondBloodline = Make<BlueprintProgression>("BloodragerShadowSecondBloodline", bp => {
                Core(bp);
                bp.AddPrerequisite<PrerequisiteNoFeature>(c => { c.Group = Prerequisite.GroupType.Any; c.m_Feature = bloodline.ToReference<BlueprintFeatureReference>(); });
            });

            // Mixed Blood archetype ("wandering" bloodline feature): every non-selection, non-spell power by class level.
            var wandering = Make<BlueprintFeature>("BloodragerShadowBloodlineWandering", bp => {
                bp.m_DisplayName = bloodline.m_DisplayName; bp.m_Description = new LocalizedString(); bp.m_DescriptionShort = new LocalizedString();
                bp.m_Icon = bloodline.m_Icon;
                bp.HideInUI = true; bp.HideInCharacterSheetAndLevelUp = true;
                foreach (var entry in bloodline.LevelEntries)
                    foreach (var feature in entry.Features) {
                        if (feature is BlueprintFeatureSelection) continue;
                        if (feature.GetComponent<AddKnownSpell>() != null) continue;
                        bp.AddComponent<AddFeatureOnClassLevel>(c => {
                            c.m_Class = bloodragerClass; c.Level = entry.Level; c.m_Feature = feature.ToReference<BlueprintFeatureReference>();
                            c.m_AdditionalClasses = new BlueprintCharacterClassReference[0]; c.m_Archetypes = new BlueprintArchetypeReference[0];
                        });
                    }
            });

            // While bloodraging.
            var baseBuff = Make<BlueprintBuff>("BloodragerShadowBaseBuff", bp => {
                bp.m_DisplayName = Strings.Make(bp.name + ".name", "Shadow Bloodrage");
                bp.m_Description = new LocalizedString(); bp.m_DescriptionShort = new LocalizedString();
                bp.m_Flags = BlueprintBuff.Flags.HiddenInUi;
            });
            baseBuff.AddConditionalBuff(shadesOfRage, shadesOfRageBuff);
            baseBuff.AddConditionalBuff(strengthOfShadows, sosBuff);
            baseBuff.AddConditionalBuff(sos13, sos13Buff);
            baseBuff.AddConditionalBuff(sos18, sos18Buff);
            rageBuff.AddConditionalBuff(bloodline, baseBuff);
            rageBuff.AddConditionalBuff(secondBloodline, baseBuff);

            BloodlineTools.ApplyPrimalistException(shadesOfRage, 4, bloodline, secondBloodline);
            BloodlineTools.ApplyPrimalistException(strengthOfShadows, 8, bloodline, secondBloodline);
            BloodlineTools.ApplyPrimalistException(strikeThroughShadow, 12, bloodline, secondBloodline);
            BloodlineTools.ApplyPrimalistException(shadowDoor, 16, bloodline, secondBloodline);
            BloodlineTools.ApplyPrimalistException(shadowWarrior, 20, bloodline, secondBloodline);
            BloodlineTools.RegisterBloodragerBloodline(bloodline, secondBloodline, wandering);
            Strings.Push();
        }
    }
}
