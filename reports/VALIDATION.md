# Validation record

Last updated: 21 December 2026, on the code in release v1.0.

## Executed checks
- Unity Test Runner (EditMode, batch mode on a copy of the project): 44/44 NUnit tests passed.
- Windows build (`Night Shift > Windows için derle`) succeeded. The build was started with `-nobetShots`, played the whole campaign automatically (main menu → 5 calls → ending) and saved 24 screenshots; the player log contains no exceptions.
- A second build without the licensed UI font (for GitHub Releases) passed the same automated playthrough with Unity's built-in font.
- `tools/verification/Run-CoreChecks.ps1`: 1,000/1,000 simulated campaigns with real content (seeds 0-999) finished all five calls without a blockage (greedy team choice, best disruption option); save round trips, localization and save-store checks.
- AI play-test: four AI players with different profiles (2 Turkish, 2 English) played the full campaign through a console text client that uses the same `DispatchGame` facade. No crash or soft-lock; invalid moves were rejected. Scores 5.5-7/10.

## Known findings (not fixed before the presentation)
- Difficulty is low: most teams reach 90-100% chance; failed disruptions rarely change the outcome. Balancing is planned after the presentation.
- In English mode, trait and super-mode descriptions in the code are not translated. They are not shown in the current UI.
- Dr. Ice's trait reduces rest to zero, so he is available for every call; the Rewind trait exists but no current hero uses it.

## Reproduction
Unity: Window > General > Test Runner > EditMode > Run All.
Headless: tools/verification/Run-CoreChecks.ps1.
Build: Night Shift > Windows için derle. Automated playthrough: `NightShift.exe -nobetShots <folder>`.