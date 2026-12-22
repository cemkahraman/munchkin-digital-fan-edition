# Smoke Test: Critical Paths

**Purpose**: Run these checks in under 15 minutes before any QA hand-off.
**Run via**: `/smoke-check` (which reads this file)
**Update**: Add new entries when new core systems are implemented.

## Core Stability (always run)

1. Game launches to main menu / lobby without crash (`Linear` URP, `InputSystemUIInputModule`)
2. New Host-Client session (Relay Join Code or Direct IP) can be started from the lobby
3. Main menu and lobby UI respond to keyboard/mouse inputs without freezing (`TextField` shortcuts suppressed while typing)

## Core Mechanic (update per sprint)

<!-- Add the primary mechanic for each sprint here as it is implemented -->
<!-- Example: "Player can complete a 5-phase turn, combat bribery, and 8.0s reaction window" -->
4. [Primary mechanic — update when first core system is implemented (5-phase turn, combat & 8.0s post-combat lock)]

## Data Integrity

5. Card catalog loads all `276` audited cards (`base_game` + `unnatural_axe`) with valid `32 B` `card_catalog_sha256`
6. Encrypted TurnEnd autosave completes without error and Recovery Lobby restores correct state (once save/load story is implemented)

## Performance

7. No visible frame rate drops on target hardware (`>= 60 FPS` on `GTX 1650`, `1080p`)
8. No memory growth or hot-path GC stalls over 5 minutes of play (once core loop is implemented)
