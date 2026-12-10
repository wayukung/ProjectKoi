# Shop System Implementation Plan

> Execute natively using superpowers:executing-plans. The user approved native implementation of the design.

**Goal:** Preloaded, reusable shops with three one-use offers and stage-dependent prices.
**Architecture:** ShopConfig owns editable item pools/pricing; ShopCoordinator owns inventory, sessions and purchase validation; ShopMenu owns uGUI display/input. Editor tooling builds prefabs and integrates the two shop rooms.
**Tech Stack:** Unity 6, C#, uGUI, Input System, existing PointWallet and run upgrades.
**Spec:** docs/superpowers/specs/2026-11-05-shop-system-design.md

## Constraints
- Tier base prices 10/20/30, +5 per sequential stage; exactly one offer per tier.
- Each offer can be bought once. Reopening preserves sold state and inventory.
- HP also heals by its upgrade amount; charge upgrades also add current charges.
- Preserve stage generation, combo suppression, subroom pause/camera ownership.
- Use current workspace because it is the connected Unity project; preserve preexisting changes.
- No package installation or dependency changes needed. No automated tests without explicit authorization; use compiler/console and authored asset inspection.

## Review focus
- Duplicate/stale buy requests cannot charge twice or grant an invalid upgrade.
- Stage context must be published before pricing; later stages use the correct ordinal.
- Doorway and shop cannot consume the same input to run two transfers/sessions.
- Destroying/closing the shop restores only suspension state it owns.
- Reopening preserves inventory and sold status; inactive preloaded menus never accept input.

## Tasks
- [x] 1. Add ShopConfig, item/offer data types, price calculation and inventory selection.
- [x] 2. Add ShopCoordinator with initialization, input overlap polling, session arbitration, wallet validation and lifecycle cleanup. Add minimal doorway guard for active shop sessions.
- [x] 3. Add ShopMenu with three offer views, affordability/sold state, purchase/close events and menu navigation.
- [x] 4. Add Editor builder for ShopConfig_Default, ShopMenu.prefab and Shop.prefab; embed Shop in both shop subroom variants under their content roots.
- [x] 5. Compile through Unity, build/inspect assets, review integration paths and check console. Report limits honestly.

## Completion record
- Coordinator placement refinement: the Shop prefab is nested under the room root, outside its inactive Content. ShopCoordinator mirrors Content visibility for the ShopVisual child. This preserves preload/stage-event initialization before entry.
- Unity compiled the runtime and Editor assemblies and ran Koi > Shop > Build Shop Prefabs successfully. The native Console displayed zero errors (existing project warnings remain).
- Inspected the ShopMenu prefab in Prefab Mode: three readable offer cards, price labels, balance, Close button, CanvasScaler, GraphicRaycaster, and ShopMenu references are authored.
- Source/asset review found no Critical, Important, or Minor issues. No gameplay/test run was performed.
- The existing stage pool remains unchanged and currently excludes subroom chunks.
