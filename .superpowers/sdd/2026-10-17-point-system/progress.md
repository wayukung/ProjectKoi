# SDD ledger — plan: docs/superpowers/plans/2026-10-17-point-system.md

## Preflight

- Task 1 PointWallet/PointSystem -> Task 2 PointOrb/PointCollector
- Task 1 PointSystem -> Task 3 EnemyPointDrop
- Task 1/2 -> Task 4 transition lifecycle
- Task 1/2 -> Task 5 HUD and scene wiring
- EnemyBase.Killed -> EnemyPointDrop

## Progress

| Task | Status | Evidence |
| --- | --- | --- |
| 1. Wallet and service | Complete | `PointSystemChecks.RunWalletChecks()` passed in Unity |
| 2. Orb and collector | Complete | PointOrb prefab has Rigidbody2D, CircleCollider2D, PointOrb; KoiPlayer has PointCollector |
| 3. Enemy drops | Complete | EnemyBase.Killed event and EnemyPointDrop added to four enemy prefabs |
| 4. Stage lifecycle | Complete | PointSystem subscribes to stage start/completion and clears orbs; new run resets wallet |
| 5. HUD and scene wiring | Complete | PointSystem scene root and top-right PointHUD wired in SampleScene |

