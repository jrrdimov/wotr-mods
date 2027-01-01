// OneAivu: for games where ToyBox lets companions take mythic paths (Pathfinder: Wrath of the Righteous).
// Lich:  the Skeletal Champion pick gains a "no champion" option that gives a Lich power instead, and without a
//        champion the later champion upgrades become Lich powers too.
// Azata: Aivu is only handed automatically to the main character. Companions choose: a superpower, or their own dragon.
// Pets that already exist in a save stay until their master is respecced. The game's respec removes the pet and
// moves its gear to the shared inventory.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Prerequisites;
using Kingmaker.Blueprints.Classes.Selection;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums;
using Kingmaker.Localization;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.FactLogic;
using UnityModManagerNet;

namespace OneAivu {
    public static class Main {
        internal static UnityModManager.ModEntry.ModLogger Log;

        static bool Load(UnityModManager.ModEntry entry) {
            Log = entry.Logger;
            new Harmony(entry.Info.Id).PatchAll(Assembly.GetExecutingAssembly());
            return true;
        }
    }

    // Companions keep the (now inert) Dragon Companion feature from the Azata progression; only the summoning is skipped.
    [HarmonyPatch(typeof(AddPet), "TryUpdatePet", new Type[0])]
    public static class AddPet_Patch {
        static readonly MethodInfo owner = AccessTools.PropertyGetter(typeof(AddPet), "Owner");
        static readonly MethodInfo data = AccessTools.PropertyGetter(typeof(AddPet), "Data");
        static bool Prefix(AddPet __instance) {
            if (__instance.OwnerBlueprint == null || __instance.OwnerBlueprint.AssetGuid != Builder.Aivu || !Builder.Ready) return true;
            var unit = (UnitEntityData)owner.Invoke(__instance, null);
            var spawned = ((AddPetData)data.Invoke(__instance, null)).SpawnedPetRef;
            return ShouldRun(unit == null || Builder.IsPlayer(unit), !string.IsNullOrEmpty(spawned.UniqueId));
        }
        // Pets already in the save keep working and levelling.
        public static bool ShouldRun(bool isPlayer, bool alreadySpawned) { return isPlayer || alreadySpawned; }
    }

    [HarmonyPatch(typeof(LocalizationManager), "OnLocaleChanged")]
    static class Locale_Patch {
        static void Postfix() { Strings.PushTo(LocalizationManager.CurrentPack); }
    }

    [HarmonyPatch]
    static class LoadPack_Patch {
        static IEnumerable<MethodBase> TargetMethods() {
            return typeof(LocalizationManager).GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(m => (m.Name == "LoadPack" || m.Name == "LoadBinPack") && m.ReturnType == typeof(LocalizationPack)).Cast<MethodBase>();
        }
        static void Postfix(LocalizationPack __result) { Strings.PushTo(__result); }
    }

    static class Strings {
        static readonly Dictionary<string, string> all = new Dictionary<string, string>();
        static readonly FieldInfo keyField = AccessTools.Field(typeof(LocalizedString), "m_Key");
        public static LocalizedString Make(string id, string text) {
            var key = Builder.NewGuid("str." + id).ToString();
            all[key] = text;
            LocalizationManager.CurrentPack?.PutString(key, text);
            var s = new LocalizedString();
            keyField.SetValue(s, key);
            return s;
        }
        public static void PushTo(LocalizationPack pack) {
            if (pack == null) return;
            foreach (var kv in all) pack.PutString(kv.Key, kv.Value);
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
            try {
                Builder.Build(g => ResourcesLibrary.TryGetBlueprint(g), (g, bp) => ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(g, bp));
                Main.Log.Log("Lich and Azata companion options added.");
            } catch (Exception e) { Main.Log.LogException(e); }
        }
    }

    public static class Builder {
        public static readonly BlueprintGuid Aivu = BlueprintGuid.Parse("cf36f23d60987224696f03be70351928");
        public const string ChampionSelection = "a9b91b7f3fd9bbd49a942a4b2e98cb11", UpgradeSelection = "a434dddab8026e947bc16eb36d18a783",
            LichPowers = "1f646b820a37d3d4a8ab116a24ee0022", AzataPowers = "8a30e92cd04ff5b459ba7cb03584fda0",
            AzataProgression = "9db53de4bf21b564ca1a90ff5bd16586", DevilProgression = "87bc9abf00b240a44bb344fea50ec9bc";
        public static bool Ready;

        static Func<BlueprintGuid, SimpleBlueprint> load;
        static Action<BlueprintGuid, SimpleBlueprint> register;
        static readonly FieldInfo allFeatures = AccessTools.Field(typeof(BlueprintFeatureSelection), "m_AllFeatures");
        static readonly FieldInfo icon = AccessTools.Field(typeof(BlueprintUnitFact), "m_Icon");
        static readonly FieldInfo removed = AccessTools.Field(typeof(RemoveFeatureOnApply), "m_Feature");
        static readonly MethodInfo clone = AccessTools.Method(typeof(object), "MemberwiseClone");

        public static bool IsPlayer(UnitEntityData unit) { return unit.IsMainCharacter || unit.IsCloneOfMainCharacter; }

        // Derived from names, so saves keep finding the same blueprints.
        public static Guid NewGuid(string name) {
            using (var md5 = MD5.Create()) return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes("OneAivu/" + name)));
        }

        static T Get<T>(string guid) where T : SimpleBlueprint {
            var bp = load(BlueprintGuid.Parse(guid)) as T;
            if (bp == null) throw new Exception("Game blueprint not found: " + guid);
            return bp;
        }
        static BlueprintFeatureReference[] List(BlueprintFeatureSelection s) { return (BlueprintFeatureReference[])allFeatures.GetValue(s); }
        static void Append(BlueprintFeatureSelection s, BlueprintFeature f) {
            allFeatures.SetValue(s, List(s).Concat(new[] { f.ToReference<BlueprintFeatureReference>() }).ToArray());
        }
        static void AddComponent(BlueprintScriptableObject bp, BlueprintComponent c, string tag) {
            c.name = "$" + c.GetType().Name + "$OneAivu" + tag;
            c.OwnerBlueprint = bp;
            bp.ComponentsArray = bp.ComponentsArray.Concat(new[] { c }).ToArray();
        }
        static T Make<T>(string id, string name, string desc, BlueprintUnitFact iconFrom) where T : BlueprintFeature, new() {
            var guid = new BlueprintGuid(NewGuid(id));
            var bp = new T { name = "OneAivu" + id, AssetGuid = guid, Ranks = 1, IsClassFeature = true, Groups = new FeatureGroup[0] };
            bp.ComponentsArray = new BlueprintComponent[0];
            AccessTools.Field(typeof(BlueprintUnitFact), "m_DisplayName").SetValue(bp, Strings.Make(id + ".name", name));
            AccessTools.Field(typeof(BlueprintUnitFact), "m_Description").SetValue(bp, Strings.Make(id + ".desc", desc));
            AccessTools.Field(typeof(BlueprintUnitFact), "m_DescriptionShort").SetValue(bp, new LocalizedString());
            icon.SetValue(bp, icon.GetValue(iconFrom));
            bp.OnEnable();
            register(guid, bp);
            return bp;
        }

        public static void Build(Func<BlueprintGuid, SimpleBlueprint> loader, Action<BlueprintGuid, SimpleBlueprint> registrar) {
            load = loader; register = registrar;
            // Look everything up first: if a game update removed something, nothing is half-changed.
            var champions = Get<BlueprintFeatureSelection>(ChampionSelection);
            var upgrades = Get<BlueprintFeatureSelection>(UpgradeSelection);
            var lichPowers = Get<BlueprintFeatureSelection>(LichPowers);
            var azataPowers = Get<BlueprintFeatureSelection>(AzataPowers);
            var azata = Get<BlueprintProgression>(AzataProgression);
            var devil = Get<BlueprintProgression>(DevilProgression);
            var aivu = Get<BlueprintFeature>(Aivu.ToString());
            var aivuPet = aivu.ComponentsArray.OfType<AddPet>().First();
            var rankOne = azata.LevelEntries.First(e => e.Level == 1);
            var devilRemoval = devil.ComponentsArray.OfType<RemoveFeatureOnApply>().First();
            var upgradeFeatures = List(upgrades).Select(r => r.Get()).Where(f => f != null).ToList();

            // --- Lich ---
            // Own copies of the power list, because the original selection is also offered at path rank 1 and the
            // level-up code tells two uses of one selection apart only by their order.
            var noChampion = Make<BlueprintFeatureSelection>("NoChampion", "No Skeletal Champion",
                "You keep the power of undeath for yourself. Instead of a skeletal champion you gain an additional Lich power, "
                + "and whenever your champion would have been upgraded you gain another Lich power instead.", lichPowers);
            noChampion.Group = lichPowers.Group;
            allFeatures.SetValue(noChampion, List(lichPowers).ToArray());

            var powerInstead = Make<BlueprintFeatureSelection>("PowerInsteadOfUpgrade", "Additional Lich Power",
                "With no skeletal champion to upgrade, you gain an additional Lich power.", lichPowers);
            powerInstead.Group = lichPowers.Group;
            allFeatures.SetValue(powerInstead, List(lichPowers).ToArray());
            AddComponent(powerInstead, new PrerequisitePet { Type = PetType.MythicSkeletalChampion, NoCompanion = true }, "NoChampion");

            foreach (var f in upgradeFeatures)
                AddComponent(f, new PrerequisitePet { Type = PetType.MythicSkeletalChampion, HideInUI = true }, "HasChampion");
            Append(upgrades, powerInstead);
            Append(champions, noChampion);

            // --- Azata ---
            var ownDragon = Make<BlueprintFeature>("OwnDragon", "Havoc Dragon",
                "You gain a havoc dragon of your own, who grows with your mythic rank. She is a second Aivu.", aivu);
            ownDragon.ReapplyOnLevelUp = true;
            AddComponent(ownDragon, (BlueprintComponent)clone.Invoke(aivuPet, null), "OwnDragon");

            var companionPick = Make<BlueprintFeatureSelection>("CompanionAzataPick", "Azata Companion's Gift",
                "There is only one Aivu, and she has already chosen her friend. Pick an Azata superpower instead, "
                + "or a havoc dragon of your own.", azataPowers);
            companionPick.Group = azataPowers.Group;
            allFeatures.SetValue(companionPick, List(azataPowers).Concat(new[] { ownDragon.ToReference<BlueprintFeatureReference>() }).ToArray());
            AddComponent(companionPick, new PrerequisiteMainCharacter { Companion = true, CheckInProgression = true, HideInUI = true }, "Companion");
            rankOne.SetFeatures(rankOne.Features.Concat(new BlueprintFeatureBase[] { companionPick }).ToList());

            // Becoming a Devil takes Aivu away in the base game; do the same for a companion's dragon.
            var removal = (RemoveFeatureOnApply)clone.Invoke(devilRemoval, null);
            removed.SetValue(removal, ownDragon.ToReference<BlueprintUnitFactReference>());
            AddComponent(devil, removal, "OwnDragon");
            Ready = true;
        }
    }
}
