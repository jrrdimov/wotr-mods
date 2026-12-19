// Stops AC recalculations from needlessly tearing down and re-granting buffs.
// Four vanilla facts combine "recalculate when AC changes" with "grant/apply another fact", so every AC update
// removes and re-adds that other fact (which fires buff events and more recalculation).
// Only the stat-change path (ModifiableValue.UpdateDependentFactsAndComponents) is affected; load, level-up and
// equipment handling still use the game's own Reapply.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.FactLogic;
using UnityModManagerNet;

namespace RecalcGuard {
    public static class Main {
        static UnityModManager.ModEntry.ModLogger log;
        static bool Load(UnityModManager.ModEntry entry) {
            log = entry.Logger;
            new Harmony(entry.Info.Id).PatchAll(Assembly.GetExecutingAssembly());
            log.Log("patched, Reapply calls replaced: " + Patch.Replaced);
            return true;
        }
        static bool warned;
        internal static void Warn(Exception e) { if (warned || log == null) return; warned = true; log.LogException(e); }
    }

    [HarmonyPatch(typeof(ModifiableValue), "UpdateDependentFactsAndComponents")]
    public static class Patch {
        public static int Replaced;
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) {
            var from = AccessTools.Method(typeof(EntityFact), "Reapply");
            var to = AccessTools.Method(typeof(Guard), "Reapply");
            foreach (var i in code) {
                if ((i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call) && Equals(i.operand, from)) {
                    i.opcode = OpCodes.Call; i.operand = to; Replaced++;
                }
                yield return i;
            }
        }
    }

    [HarmonyPatch(typeof(MountedShield), "OnTurnOn")]
    public static class RememberPatch {
        static readonly MethodInfo fact = AccessTools.DeclaredPropertyGetter(typeof(MountedShield).BaseType, "Fact");
        public static void Postfix(MountedShield __instance) {
            try { var f = fact.Invoke(__instance, null) as EntityFact; if (f != null) Guard.RememberMounted(f); } catch (Exception e) { Main.Warn(e); }
        }
    }

    public static class Guard {
        static readonly BlueprintGuid TowerTouch = BlueprintGuid.Parse("68666566c506d344bad1e30bc3194fed");
        static readonly BlueprintGuid RayShield = BlueprintGuid.Parse("e92cb7c4c900dcf4282def347af42b9c");
        static readonly BlueprintGuid MountedShieldBuff = BlueprintGuid.Parse("7514ebdb264362544a4fe104cd4637de");
        static readonly BlueprintGuid GuardianAxe = BlueprintGuid.Parse("f04f701dbed84824b0618bd9b0d1a556");
        static readonly BlueprintGuid GuardianAxeBuff = BlueprintGuid.Parse("998f40be07964ec797a9fb2ec77057b8");
        static readonly BlueprintGuid GuardianShield = BlueprintGuid.Parse("937a539859794e8faef92aa55ce6e452");

        sealed class Seen { public object Shield; public object Mount; public long Sig; }
        static readonly ConditionalWeakTable<EntityFact, Seen> seen = new ConditionalWeakTable<EntityFact, Seen>();

        public static void Reapply(EntityFact fact) {
            bool skip = false;
            try { skip = CanSkip(fact); } catch (Exception e) { Main.Warn(e); }
            if (!skip) fact.Reapply();
        }

        static bool CanSkip(EntityFact fact) {
            var bp = fact.Blueprint as BlueprintUnitFact;
            if (bp == null) return false;
            var id = bp.AssetGuid;
            // The granted buff already recalculates itself on AC changes; the feature itself has nothing to refresh.
            if (id == TowerTouch || id == RayShield) return true;
            if (id == MountedShieldBuff) return MountedUnchanged(fact);
            if (id == GuardianAxe) return AxeUnchanged(fact);
            return false;
        }

        // The mount's bonus depends only on the rider's shield and shield modifiers.
        static bool MountedUnchanged(EntityFact fact) {
            var unit = fact.Owner as UnitEntityData;
            Seen old;
            if (unit == null || !seen.TryGetValue(fact, out old)) return false;
            var now = Snapshot(unit);
            return old.Sig == now.Sig && ReferenceEquals(old.Shield, now.Shield) && ReferenceEquals(old.Mount, now.Mount);
        }

        static Seen Snapshot(UnitEntityData unit) {
            long sig = 17;
            foreach (var m in unit.Stats.AC.Modifiers) {
                var d = m.ModDescriptor;
                if (d != ModifierDescriptor.Shield && d != ModifierDescriptor.ShieldEnhancement && d != ModifierDescriptor.ShieldFocus) continue;
                // order-independent
                sig += ((long)m.ModValue + 1000) * 1000003L * ((int)d + 1) + (m.ItemSource == null ? 0 : RuntimeHelpers.GetHashCode(m.ItemSource));
            }
            return new Seen { Sig = sig, Shield = unit.Body.SecondaryHand.MaybeShield, Mount = unit.GetSaddledUnit() };
        }

        // Called every time the bonus is really (re)applied, so the comparison is always against what is in effect.
        internal static void RememberMounted(EntityFact fact) {
            var unit = fact.Owner as UnitEntityData;
            if (unit == null) return;
            seen.Remove(fact);
            seen.Add(fact, Snapshot(unit));
        }

        // The axe's extra buff is on exactly while its wielder also has the matching shield's feature.
        static bool AxeUnchanged(EntityFact fact) {
            var unit = fact.Owner as UnitEntityData;
            if (unit == null) return false;
            return Has(unit, GuardianShield) == Has(unit, GuardianAxeBuff);
        }

        static bool Has(UnitEntityData unit, BlueprintGuid id) {
            foreach (var f in unit.Facts.List) {
                var b = f.Blueprint as BlueprintUnitFact;
                if (b != null && b.AssetGuid == id) return true;
            }
            return false;
        }
    }
}
