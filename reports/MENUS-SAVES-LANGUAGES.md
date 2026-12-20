# Menus, checkpoint saves and languages

- First launch opens the main menu in English. Language changes take effect immediately and are stored with PlayerPrefs (`nightshift.language`).
- Start Game creates a new campaign after confirmation when a checkpoint exists. Continue is enabled only for a validated, unfinished checkpoint.
- The bottom-right vector gear opens settings, language, restart, main menu and quit. Settings pause travel and suspend the result animation. Escape opens/closes settings or closes an open personnel file.
- Every resolved mission writes a checkpoint after XP/stress/conditions/flags/synergy have been applied. Spending result-screen skill points updates the checkpoint. Resume starts the next call; unfinished mission selections are discarded. The initial campaign boundary is also saved.
- Checkpoints include base stats, XP/unspent points, stress, streak/super status, conditions and remaining recovery, coffee, story flags, completed mission results, synergy and rewind usage. Version/roster/mission order are validated before enabling Continue.
- File: `Application.persistentDataPath/night-shift-save.json`, atomically replaced with a `.bak` fallback. Quitting never replaces a checkpoint with a partially completed mission. Development captures use an isolated `DevCapture` directory.
- Four optional art slots under `Assets/Nobet/Resources/Menu`: `start.png`, `ending_good.png`, `ending_mixed.png`, `ending_bad.png`. A charcoal background is used until art is supplied. The most recent ending controls the menu slot; a new campaign selects start.
- Turkish is retained as the canonical story source. `Resources/Content/localization.json` contains English story, options, results, bios, tutorial and interface translations. Labels retain their source text for reversible language changes. Proper character/district names are retained.

## Validation

44 core tests; 1,000 completed simulated campaigns; 500 JSON checkpoint round trips across 100 campaigns; 20 headless localization checks; 6 isolated save-store checks (replace/backup/corruption). C# adapter compilation also checked independently.

The headless adapters substitute Unity host services. Additional live verification was completed in the existing Unity editor: initial English main menu, instant Turkish/English switching, tutorial and mission translations, in-game gear settings, mission completion, return to menu and Continue loading mission 2 with saved rest state. The batch build was initially blocked by the open editor; building from that editor then succeeded. The updated Builds/Windows/NightShift.exe was launched and Continue restored the same mission-2 checkpoint in the standalone player. The player was left at the main menu in English. A demonstration checkpoint with mission 1 completed remains; Start Game can create a fresh run after confirmation. Final artwork is still intentionally pending.

Update: Pause settings now contain Options, Restart Game, Main Menu, Quit Game and Back; language controls are inside Options. Character display names are localized (Black Star, Dr. Ice, Ghost, Demon Wolf, Super Nova / Kara Yildiz, Dr. Buz, Hayalet, Iblis Kurt, Super Nova). Core IDs and existing saves remain unchanged. Travel initials track the localized names and update on a language switch. English/Turkish name switching and the nested Options screen were verified live in Unity; Windows build succeeded after these changes.
