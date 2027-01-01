# One Aivu Is Enough

For games where companions take mythic paths (for example through ToyBox). In the base game, every Azata companion gets their own Aivu and every Lich companion gets a skeletal champion. This mod lets them take something else instead.

- **Lich:** the Skeletal Champion pick gains "No Skeletal Champion", which gives a Lich power. Without a champion, each later champion upgrade pick offers a Lich power too. Also available to the main character.
- **Azata companions:** Aivu no longer arrives automatically. At path rank 1 they pick from "Azata Companion's Gift": one Azata superpower, or "Havoc Dragon" for a dragon of their own (not yet tested in play).
- **Main character:** an Azata main character gets Aivu exactly as before.

Existing saves: pets that are already there stay until their master is respecced. The game's respec removes the pet and should return its gear to the shared inventory.

Saves: a character who took one of the new options needs the mod to load correctly. Don't remove it mid-campaign.

How it works: a prefix on `AddPet.TryUpdatePet` skips the automatic Aivu for anyone but the main character, and the new options are added after `BlueprintsCache.Init`. Blueprint GUIDs are MD5 of `OneAivu/<name>`, so they stay stable across rebuilds.

Player.log: `[OneAivu] Lich and Azata companion options added.`
