# Shop System Design

## Intent and agreed behavior

Create a reusable shop prefab that opens a menu with E (and gamepad west/X, matching doorway interaction). Shop objects and coordinators exist with their generated chunk/subroom, before interaction. Each shop offers exactly three slots: one Tier 1 item, one Tier 2 item, and the Tier 3 combined item. Each slot can be purchased once. Players may buy any or all remaining slots while they have enough points. Offers, prices and sold status persist when reopening the same shop.

## Inventory and prices

- Tier 1: randomly select +1 Max HP or +1 Max Charge.
- Tier 2: randomly select +2 Max HP or +2 Max Charge.
- Tier 3: +1 Max HP and +1 Max Charge.
- A shared ShopConfig ScriptableObject exposes the item pools and three tier base prices (10, 20, 30) plus a price increase per stage (5).
- Stage ordinal = (CurrentLevel - 1) * 3 + (CurrentStage - 1), continuing across levels. Price = tier base price + stage ordinal * price increase. Thus 1-1 costs 10/20/30 and 1-2 costs 15/25/35.
- Inventory is prepared once per shop instance after its generated stage context is available, not rerolled by opening the menu. Editor-authored instances also resolve their current stage before first interaction.
- Prices and item upgrades must be positive/valid before offers can be purchased.

## Responsibilities and approaches

**Recommended choice: validation belongs to ShopCoordinator.TryPurchase(slotId).** It owns the available offers, stage pricing, sold state, active player/session and point wallet. Before spending, it checks that the menu session is active, the player is alive, the offer exists and is unsold, the needed upgrade components exist, and points are sufficient. PointWallet.TrySpend is the final affordability check. A reentry guard prevents duplicate purchase callbacks while wallet/UI events execute.

ShopMenu receives offer snapshots and current balance. It displays three options, their prices, affordability and SOLD OUT state. It sends BuyRequested(slotId) and CloseRequested events to the coordinator; it never spends points or applies upgrades.

Alternatives considered:
- A separate ShopValidator service adds another owner and wiring for rules that currently have only one caller. Extract it later if multiple purchase systems genuinely share these rules.
- Menu-owned validation is insufficient because disabled buttons alone cannot protect repeated/stale purchase requests or enforce wallet state. The menu may reflect affordability, but the coordinator owns the decision.

## Upgrades and lifetime

Use KoiHealth.AddRunMaxHealth(amount, amount), so every maximum HP gained also heals one current HP. Use KoiStamina.AddRunCapacity(amount), so capacity bonuses survive style changes and also grant the added current charges. Tier 3 applies both. Existing run reset APIs remove purchased upgrades on run restart; normal stage transitions retain them. A successful purchase marks only its slot sold and immediately refreshes the menu and balance.

## Interaction and UI

Use explicit collider overlap polling and a fresh E / gamepad-X press, following SubroomTrigger and SubroomController. This also works during Leap collision exclusions. Show a nearby E / X SHOP prompt while eligible. Prevent simultaneous doorway/shop transfers and simultaneous shop sessions.

The shop prefab contains the coordinator, a simple replaceable shop visual, an interaction volume, and an inactive preloaded ShopMenu Canvas. The menu shows current points, three upgrade/price buttons, sold/insufficient-points states and a Close button. Mouse and EventSystem navigation use the existing input setup. Escape/gamepad cancel closes the menu. Only the active shop menu accepts purchase input.

Opening the menu suspends player movement/physics through the existing suspension API. Closing restores the previous state and requires fresh gameplay input release. Existing subroom world pause and camera locks remain owned by SubroomController; the shop does not change Time.timeScale. Destroying/disabling a shop during stage replacement closes its menu and restores any state it owns.

## Prefab integration

Create a standalone reusable Shop prefab with an explicit ShopConfig reference. Include it in both Shop subroom variants, so it is generated as part of each chunk's room subtree. Do not change which chunk entries are enabled in StageConfig; pool selection remains designer-controlled. Shop instances must resolve the correct generated stage before rolling inventory and pricing, since the stage controller publishes stage start after replacing the chunks.

## Verification and tooling

Match the existing uGUI project conventions and inspect referenced prefabs before modifying them. Validate scripts with the connected Editor and inspect the resulting prefab hierarchy, component references and console. Unity MCP is currently unavailable in this chat. The Unity CLI is installed, but the project's manifest contains the Coplay MCP package and no Unity Pipeline package; CLI Editor connection is currently unavailable. Use available Editor/Computer Use tools where possible and report verification limits honestly.
