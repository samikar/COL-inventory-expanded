# Caves of Lore — Inventory Expanded

Version 0.7.4 adds filtering to the **Inventory** tab during combat and retains the blacksmith's **Forge Item** filters.
The development baseline is Windows x64, Steam build 27461508, Unity 2022.3.62f3 (Mono).

## Install from a ZIP

Choose **Full** for a clean Windows x64 installation. Choose **PluginOnly** to update Inventory Expanded or install it alongside an existing BepInEx 5 setup. Full includes BepInEx 5.4.23.6. Avoid overwriting an existing loader or custom configuration.

1. Close the game and back up your saves.
2. In Steam, right-click Caves of Lore and choose **Manage > Browse local files**. Locate the folder containing `Caves of Lore.exe`.
3. Copy the contents of the ZIP directly into that folder. Merge the BepInEx folders and replace the old mod DLL when updating.
4. Start the game, open the party inventory outside combat and press **F6**.

Players do not need the SDK or developer tools. To remove the mod, close the game and delete only `BepInEx\plugins\InventoryExpanded`.

## Equipment spells in combat

The fix pairs each character's equipment with their own spells when the game checks prerequisites. The game still decides which spells are unlocked. Look for `Equipment spell lock fix registered` in the BepInEx log.

Run `.\Test-SpellLocks.ps1` after building. In game, use a character who relies on a staff for Ice Block and has yet to meet its prerequisite. Cast a spell, let a different party member use a non-spell ability, then check that Ice Block remains visible on the caster's next turn without opening inventory. Remove the staff and verify that access goes away if no other source grants the spell.

## Stack duplicates

Click the stacked bars above Sort to consolidate compatible items across **every shared inventory page**, including items hidden by a filter. The button acts immediately. Hover for a reminder of its scope. The original single-item stacking button remains available.

Stack All fills earlier partial stacks first. With a limit of 99, stacks of 70, 50 and 40 become 99 and 61. Full stacks stay in place. The button reports the quantity moved and slots freed, and preserves the active filter. Empty slots remain where they were freed.

Stack All skips containers, unique or modified items, items with active stat effects, locked items and non-stackable items. It respects the game's material and modifier checks and keeps different recorded resale prices, sale marks, identification states and custom names separate. Equipped gear and items inside chests are outside the shared list. Finish dragging, splitting or transferring before stacking.

Run `.\Test-Stacking.ps1` after building to exercise the planner with a stand-in for the game's compatibility check. For in-game testing, use a backed-up save. Split an item, apply an unrelated filter, stack twice, and verify total quantities, empty slots, selection and equipment. Save to a separate slot and reload to verify persistence.

## Find an item

Open the regular shared inventory and press **F6** or click the **funnel beneath Sort** on the left. Search ignores case and requires every word to match somewhere on the item. Try `chitin` with **Gloves**, `resist fire`, or `magic missile` with **Rings**. A ring granting that spell can match even when its name contains neither word.

Search includes item notes, spellbook entries, granted spell and skill names, aura names, damage types and formatted bonus text. It skips undiscovered bonuses and full descriptions of linked skills. Search text is cached between keystrokes and cleared on native inventory refreshes.

- **Item type** covers the sorting menu's 16 groups. Books includes spellbooks, lore books and the Codex. Gems & Ore includes Iron Ore, Silver Ore, Corundum Ore, Manatite and Elder Stone. Ingredients excludes those five.
- **Equipment slot** includes Helmets for headwear and Gloves for hand gear. Chest is a torso slot. Chests in the item type section are containers.
- **Unidentified** and **Sellable** can be combined with any category. Sellable checks the game's sale flag and excludes both locked and sale-locked items. It does not check merchant preferences or forging eligibility.
- **Newest** and **Value** order the filtered grid from highest to lowest using pickup time or calculated item value. Click the selected order again to return to inventory order. Neither changes the stored inventory.
- **Archery** groups arrows and quivers. **Bows** shows the weapons themselves. **Shields** excludes ammunition even when equipped in the off hand.
- Weapon class and handling combine. Click a selected weapon option again to clear it. **Weapons** clears both while keeping weapons only. Handling follows the game's base weapon type, regardless of a character's special abilities.
- **All** keeps your text and clears the categories. **Reset** clears everything.
- Press **Done** or **F6** to collapse the controls. Matching items occupy consecutive slots in the normal grid. Use the game's page buttons to browse and click an icon to inspect the item.
- The funnel turns gold while filtered. Hover over it for a summary and match count. Click the **X** below it to restore the ordinary inventory and enable dragging again. Closing the inventory clears the filter.

At the blacksmith, choose **Forge Item**, then press **F6** or use the funnel. Select a result and close the filter window before forging. The game still determines which items and materials qualify. Forging clears the filter and returns to the selected item's original inventory page. Leaving Forge Item clears the filter too. Stack All stays hidden during forging.

During combat, open the character's **Inventory** tab and use **F6** or the funnel as usual. Stack All stays hidden. The game controls who can equip or use items. The quick-use list, battle loot, trading, other services and transfers remain outside the filter.

Filter changes, clearing and filtered paging pause during actions such as dragging, equipping, identifying and confirming a discard. Finish or cancel the action to resume with the same filter. Selecting an ordinary stack still allows filtering.

## Filter regression checks

In combat, look for `Combat inventory filtering registered` in the BepInEx log. Open the full Inventory tab, search for `chitin` and check that typing does not close the inventory or trigger an ability. Verify selection on a later filtered page, then close inventory and confirm combat shortcuts work again.

Run `.\Test-InventoryActions.ps1` to check when filtering and stacking are allowed. In game, select a stack and open the filter with F6. Apply a filter, select a matching item, open the discard confirmation and try F6, Clear and paging. Cancel the discard and verify the same item and filter remain selected and the controls work again.

After building, run `.\Test-Categories.ps1` in Windows PowerShell to check the compiled filters against the game's item types. Pass `-GameDir` for another installation.

Run `.\Test-Search.ps1` for matching and cache tests using stand-ins for Unity localization and bonus formatting. In game, compare an identified ring's bonus text with the search results, check an unidentified item, then identify it and search again.

- Check that the funnel sits below Sort and the top tabs remain unobstructed. Change inventory slot size, hover the active funnel, and clear with the X.
- Open the filter at 16:9. The grid and portraits should stay visible. Check the gold selected buttons, the longest labels, and search input. The window logs its font name to Unity's Player.log.
- Check that arrows and quivers appear in Archery and stay out of Shields. Select Bows to see bows separately. Reset and search for `archery` to check category keyword matching.

- Type `chitin` one letter at a time. Check that the inventory stays open and no camp or torch action fires. Close the filter and confirm the normal inventory hotkey works again.
- Combine a material with Gloves, then switch to Helmets. Verify each listed item has the selected slot. Check an empty result and Reset.
- Select Swords and switch between One-handed and Two-handed. Click the first result and compare the filtered `first` index with `Item Stats Num` in Player.log. Repeat with Ranged and Bows.
- Test a search with multiple pages and an incomplete last page. Verify the page counter, empty cells, and original page after Clear. Check dragging is blocked during filtering and restored afterward.
- The game reads keyboard state through both `KeyMapperController` and direct Unity calls in `PlayerController.Update`. After game updates check Unity's Player.log for the guarded keyboard read count and retest shortcut isolation.

## Developer setup on another machine

1. Close the game and back up `SAVEGAME*` from both `%USERPROFILE%\AppData\LocalLow\Red Plume LLC\Caves of Lore` and the game's `Caves of Lore_Data\StreamingAssets` into separate folders outside the repository.
2. Install the .NET 10 SDK. The plugin targets .NET Standard 2.1.
3. Extract `BepInEx_win_x64_5.4.23.6.zip` from the [official release](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) beside `Caves of Lore.exe` in a clean game installation. Verify the archive with `Get-FileHash` before extraction. Expected SHA-256 is `6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755`.
4. Run `dotnet tool restore` from the repository root to install the pinned ILSpyCmd version.

## Build and deploy

Run these commands in PowerShell from the repository root.

```powershell
# Compile only
.\build.ps1

# Build Full and PluginOnly ZIPs in dist without deploying
.\build.ps1 -Package

# Close the game first. Rebuild and copy only InventoryExpanded.dll
.\build.ps1 -Deploy
```

The default game folder is `D:\SSD3Pelit\SSD3Steam\steamapps\common\Caves of Lore\CavesOfLore`. Pass `-GameDir 'D:\path to game'` to override it. The build references local game and loader DLLs directly. Keep any local decompiler output under the ignored `decompiled/` directory.

Packaging downloads the official Windows loader, third-party notices and Unity Doorstop source from GitHub on first use. It verifies SHA-256 checksums before using files from `obj/package-cache`. Only the compiled plugin, installation instructions and verified dependencies go into the ZIPs.

## Runtime check and removal

On the next launch, look for `Inventory Expanded loaded` in `BepInEx\LogOutput.log`. A successful build alone does not establish runtime compatibility.

Load a save, open the shared inventory, advance one page if available, then close and reopen it. Look for `ToggleInventory` and `PopulateSharedInventory` messages. The latter reports the zero-based start offset, list length including placeholders, configured slot count, occupied count and one sample stack. Consecutive identical summaries are suppressed until the inventory toggles.

Normally the game maps a slot to `partyController.inventoryItems[itemStartNum + slot]`. While filtered, the renderer changes only the destination slot and visibility checks. Click handlers use the reverse mapping. The underlying inventory and its page offset stay in place. Filtered page summaries go to Unity's Player.log.

On Steam build 27461508, Unity destroyed the plugin object during startup before the first inventory refresh. Calling `UnpatchSelf()` in `OnDestroy` removed the hooks too early. Keep the static callbacks installed for the game session. The `Plugin object destroyed` log entry is expected on this build.

The 0.2.2 live test matched the game's page offsets of 0, 40, 80, 120 and 160 with 480 entries and 40 visible slots. Closing and reopening preserved offset 80. Read these values at runtime because they can differ from the class defaults.

To disable this plugin, close the game and move `BepInEx\plugins\InventoryExpanded\InventoryExpanded.dll` outside the game directory. To disable the entire loader on this installation, move the added `winhttp.dll` out of the game directory as well. This affects all BepInEx plugins.
