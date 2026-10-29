# SDD ledger — plan: docs/superpowers/plans/2026-10-29-star-dart-upgrade-pickup.md

Pre-flight: Task 1 produces health upgrade/reset APIs consumed by Task 3; signatures match. Task 2 produces style switching/capacity APIs consumed by Tasks 3 and 4; signatures match. Task 3 produces the prefab consumed by designers after implementation; no code interface conflict.

Ruling: Stay in the active workspace instead of making a clean worktree — it contains the connected Unity project and substantial pre-existing uncommitted project state; a detached clean worktree would omit the configuration being extended — cost if wrong: unrelated workspace changes remain mixed with this feature.

Ruling: Do not add/run automated tests — developer instruction forbids doing so unless asked; use Unity compilation, console, and prefab inspection — cost if wrong: runtime behavior receives less automated regression coverage.

Task 1: in progress.

Task 1: complete — run-scoped max HP growth/healing and run reset added; script validation reported 0 errors.
Task 2: complete — style switching preserves capacity bonus and clamps current charges; run restart restores starting style and clears capacity bonus; script validation reported 0 errors.
Task 3: complete — pickup grants upgrades once and gracefully handles no alternate style; Unity imported prefab with SpriteRenderer, CircleCollider2D, and StarDartUpgradePickup; all 3 style references are assigned.
Task 4: complete — RestartRun resets run-scoped health/style/charge upgrades; Unity console query returned 0 errors.

Final review: fresh read-only reviewer found no Critical, Important, or Minor issues; Ready to merge.
Verification: Unity validation on all modified scripts reported 0 errors; Unity console returned 0 errors; automated tests intentionally not run per developer instruction.
