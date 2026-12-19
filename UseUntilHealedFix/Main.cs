// "Use until fully healed" from the inventory checks the item's stop conditions with the party member who
// actually uses the item as the caster. Those conditions come from potions, where user == target, and include
// "caster does not have Negative Energy Affinity". When the item is borrowed by someone else (e.g. an undead/lich
// caster using a cure wand on the selected character), the check looks at the wrong unit and the loop never starts.
// Plain "Use" does not run these checks, which is why it works. Evaluate them with the target as the caster instead.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Equipment;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.MVVM._VM.Slots;
using Kingmaker.UnitLogic.Abilities.Components.TargetCheckers;
using Kingmaker.Utility;
using UnityModManagerNet;

namespace UseUntilHealedFix {
    public static class Main {
        static bool Load(UnityModManager.ModEntry entry) {
            new Harmony(entry.Info.Id).PatchAll(Assembly.GetExecutingAssembly());
            entry.Logger.Log("patched, CanUse calls replaced: " + Patch.Replaced);
            return true;
        }
    }

    [HarmonyPatch(typeof(ItemSlotVM), nameof(ItemSlotVM.UseItemWhileCan))]
    public static class Patch {
        public static int Replaced;
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) {
            var from = AccessTools.Method(typeof(MarkUsableWhileCan), nameof(MarkUsableWhileCan.CanUse));
            var to = AccessTools.Method(typeof(Patch), nameof(CanUse));
            foreach (var i in code) {
                if ((i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call) && Equals(i.operand, from)) {
                    i.opcode = OpCodes.Call; i.operand = to; Replaced++;
                }
                yield return i;
            }
        }
        public static bool CanUse(MarkUsableWhileCan mark, UnitEntityData user, TargetWrapper target) {
            var t = target?.Unit;
            return mark.CanUse(t ?? user, target);
        }
    }

    // Give healing/inflict scrolls the same "use until fully healed" option that potions have (and that the
    // WandsUseWhileCan mod gives wands), by sharing the matching potion's stop conditions. Each repeat uses a scroll.
    [HarmonyPatch(typeof(BlueprintItemEquipment), nameof(BlueprintItemEquipment.UseWhileCanComponents), MethodType.Getter)]
    public static class Scrolls {
        static readonly string[] Potions = {
            "d52566ae8cbe8dc4dae977ef51c27d91", "f991f3051c3b9e64fabc87891077b613", "e76d14096063ee041bdb1d13d8172599",
            "1f45a09f2e072ea4e8d52fadcd7e66f3", "115c4dcc899ce9747a6e97335955092a", "a9991bfea27096f46bb7b4ccf0fb7eb7",
            "5865436f0210e3b4e8f6bb2144fdff7c", "6cb2eb1b20c05be458e65ba6e91f71f2", "f3132b08c5942ba4db998b8dcc794409" };
        static Dictionary<string, MarkUsableWhileCan[]> byAbility;
        static bool warned;
        static Dictionary<string, MarkUsableWhileCan[]> Build() {
            var d = new Dictionary<string, MarkUsableWhileCan[]>();
            foreach (var id in Potions) {
                var p = ResourcesLibrary.TryGetBlueprint<BlueprintItemEquipmentUsable>(id);
                if (p == null || p.Ability == null) continue;
                var c = p.UseWhileCanComponents;
                if (c != null && c.Length > 0) d[p.Ability.AssetGuidThreadSafe] = c;
            }
            return d;
        }
        public static void Postfix(BlueprintItemEquipment __instance, ref MarkUsableWhileCan[] __result) {
            try {
                if (__result != null && __result.Length > 0) return;
                var u = __instance as BlueprintItemEquipmentUsable;
                if (u == null || u.Type != UsableItemType.Scroll || u.Ability == null) return;
                if (byAbility == null) byAbility = Build();
                MarkUsableWhileCan[] c;
                if (byAbility.TryGetValue(u.Ability.AssetGuidThreadSafe, out c)) __result = c;
            } catch (Exception e) { if (!warned) { warned = true; UnityEngine.Debug.LogException(e); } }
        }
    }
}
