# WotR mods

Small standalone [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) mods for Pathfinder: Wrath of the Righteous. MIT licensed. Download builds from [Releases](../../releases) or Nexus Mods (author: slythernim).

| Mod | What it does | Needs | Safe to remove mid-save |
|---|---|---|---|
| [OneAivu](OneAivu/) | Lets companions on the Azata and Lich paths take a superpower or Lich power instead of a duplicate Aivu or skeletal champion. | UMM (ToyBox or similar to give companions mythic paths) | No |
| [RecalcGuard](RecalcGuard/) ([Nexus](https://www.nexusmods.com/pathfinderwrathoftherighteous/mods/1325)) | Stops four vanilla features (Tower Shield Specialist, Ray Shield, Mounted Shield, DLC3 Guardian Battleaxe) from removing and re-adding their buffs on every AC change, which causes freezes in buff-heavy fights. | UMM | Yes |
| [ShadowBloodline](ShadowBloodline/) ([Nexus](https://www.nexusmods.com/pathfinderwrathoftherighteous/mods/1326)) | Adds the tabletop Shadow bloodline for Bloodragers (light rules adapted). Works with Mixed Blood, Primalist, Greenrager and mythic Second Bloodline. | UMM, TabletopTweaks-Core (TTT-Base optional) | No |
| [UseUntilHealedFix](UseUntilHealedFix/) ([Nexus](https://www.nexusmods.com/pathfinderwrathoftherighteous/mods/1327)) | Fixes "Use until fully healed" doing nothing when the item is used by a party member with Negative Energy Affinity, and adds the option to Cure/Inflict Wounds scrolls. | UMM | Yes |

## Install

Drag the release zip into UMM's Mods tab, or extract its folder into `<game>/Mods/`. Each mod writes a confirmation line to `Player.log` (see its folder's README).

## Building

Each mod is a single `Main.cs`. Compile against the game's `Wrath_Data/Managed/*.dll`, `UnityModManager/UnityModManager.dll` and `0Harmony.dll`, e.g. with mono's `mcs -target:library`. ShadowBloodline also references TabletopTweaks-Core and needs a publicized `Assembly-CSharp.dll`; see `ShadowBloodline/build.sh`.
