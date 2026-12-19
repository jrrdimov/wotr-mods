# Recalc Guard

Some features in Wrath "recalculate when AC changes" and also grant another buff. In vanilla, every AC update removes and re-adds that buff, which fires more buff events and can trigger more AC updates. In buff-heavy fights this shows up as freezes of a second or more.

This mod skips the redundant remove/re-add for:

- Tower Shield Specialist (touch-AC shield bonus)
- Ray Shield
- Mounted Shield (only when the rider's shield bonus and mount are unchanged)
- Guardian Battleaxe from the DLC3 Guardian set (only when its paired-shield buff is already correct)

Only the stat-change path (`ModifiableValue.UpdateDependentFactsAndComponents`) is patched. Loading, level-up and equipment changes still use the game's normal refresh. Stores nothing in saves.

Player.log: `[RecalcGuard] patched, Reapply calls replaced: 1`
