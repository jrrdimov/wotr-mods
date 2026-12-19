# Use Until Healed Fix

**Bug:** "Use until fully healed" checks its stop conditions (`MarkUsableWhileCan`) with the party member who actually uses the item as the caster. The conditions come from potions (user = target) and include "caster lacks Negative Energy Affinity". When another party member with Negative Energy Affinity is borrowed to use the item, the loop never starts. Plain "Use" doesn't run these checks.

**Fix:** a transpiler on `ItemSlotVM.UseItemWhileCan` evaluates the conditions with the target as the caster.

**Bonus:** the nine Cure/Inflict Wounds scrolls get the matching potion's "use until fully healed" conditions. Each repeat consumes a scroll.

Stores nothing in saves.

Player.log: `[UseUntilHealedFix] patched, CanUse calls replaced: 1`
