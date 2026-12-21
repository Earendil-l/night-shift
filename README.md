# Night Shift — Hero Dispatch Management System

A map-based team management game in which you play the operator of a hero dispatch center on the night shift in Istanbul.
Built with Unity as the term project for the *Software Design & Architecture* course.

> **Inspiration:** The core gameplay loop is inspired by the dispatch mechanic of AdHoc Studio's *Dispatch*
> (a call comes in, a team is chosen, and the success chance is calculated from how well their stats match).
> The characters, story, mission chain, rules, map and interface are original to this project. No code, art or text from the original game was used.
> The game is playable in **English** (default) and **Turkish**; the language can be switched at any time from the settings.

## The game

- **Main menu:** Start Game, Continue, Settings and Quit, over illustrated menu art. The in-game gear button opens a pause menu (Options with language, Restart Game, Main Menu, Quit Game).
- **Map:** The top two-thirds of the screen show Istanbul, from Beylikdüzü–Arnavutköy in the west to Üsküdar–Kadıköy in the east. Calls appear on the map as pulsing markers, and the team travels from headquarters in Gayrettepe to the incident.
- **Mission chain (5 calls):** Marmaray Sirkeci → Haydarpaşa Port → Grand Bazaar → Alibeyköy Dam → Maiden's Tower. The outcome of each mission changes the difficulty and briefing of the missions that follow. There are three possible endings.
- **Roster (5 heroes):** Shown as cards in the bottom third of the screen. A card shows only the hero's picture. Clicking a card opens the **Personnel File**, with a stat radar chart, stress and biography, and arrows to browse the other heroes.
- **Card states:** Every hero has up to three cards:
  - **Normal**
  - **Injured:** after a failed mission, until the injury heals (a demoralized hero also shows this card)
  - **Super:** after 3 successful missions in a row, until the next failure
- **Save / Continue:** A checkpoint is saved after every resolved mission, so a campaign can be continued later.

| # | Hero (EN / TR) | Role | Trait | Super mode |
|---|---|---|---|---|
| 1 | BLACK STAR / KARA YILDIZ | Cybernetic field operator | *Roket İtki* (Rocket Thrust): +2 on Strength and Speed checks during disruptions | *Tam İtki* (Full Thrust): Strength +2, Speed +2, Intelligence +1 |
| 2 | DR. ICE / DR. BUZ | Ice control / science | *Buz Yenilenmesi* (Ice Regeneration): rests one call less, so is back on duty immediately | *Buz Devi* (Ice Giant): Strength +3, Endurance +2 |
| 3 | GHOST / HAYALET | Hacker / cyber support | *Hayalet Bağlantı* (Ghost Link): works remotely and cannot be injured; after a failure is demoralized for one call | *Hayalet Ağ* (Ghost Net): Intelligence +1, Speech +1 |
| 4 | DEMON WOLF / İBLİS KURT | Hunter / close combat | *Kurt Ruhu* (Wolf Spirit): heals through blood, so an injury lasts only one call | *Boz Kurt* (Grey Wolf): Strength +2, Speed +1, Endurance +2 |
| 5 | SUPER NOVA / SÜPER NOVA | Cosmic energy / heavy response | *Yıldız Enerjisi* (Stellar Energy): an energy body that cannot be injured, but rests two calls after a mission | *Nova Taşkını* (Nova Surge): Strength +2, Speed +2, Endurance +1 |

All five heroes have normal and super cards. Every hero except Super Nova also has an injured card; Super Nova cannot be injured, so it does not need one.

## Design summary

**Problem:** Managing a chain of connected crisis calls with a small team that gets tired.

**Main use cases**
1. The operator clicks a call on the map and reviews its requirements.
2. The operator checks the heroes' personnel files and builds a team from the available heroes, up to the call's capacity.
3. The operator sends the team. During the mission, they choose how to react to a **disruption**.
4. The debrief shows XP, level-ups, stress, injuries, super mode and synergy progress, and the operator spends stat points.
5. Each mission's outcome (a story flag) affects the missions that follow. After 5 calls, one of three endings is shown.
6. The operator can quit and later continue the campaign from the last checkpoint, and switch the language between English and Turkish.

**Key quality attributes**
- **Modifiability / reusability:** The game rules live in a core that does not depend on Unity. The same core can be moved to another game, a console app or a web API.
- **Extensibility:** New heroes, traits or missions can be added without changing existing code. Content lives in JSON files, and traits are separate classes.
- **Testability:** Randomness is injected (`IRandomSource`), so every rule can be verified with unit tests. The core is also compiled and checked outside Unity (`tools/verification`).

## Architecture

The project follows a Ports & Adapters (hexagonal) approach: the core depends on no engine or UI types.
The code folder and namespace use `Nobet`, the project's original working title.

```
Assets/Nobet/
├── Core/                 Nobet.Core.asmdef  (noEngineReferences: true → cannot use UnityEngine)
│   ├── Stats/            StatBlock (immutable value object), StatType (Force, Speed, Intellect, Charisma, Grit)
│   ├── Heroes/           Hero (card state, super mode), ITrait + traits, IHeroCondition states
│   ├── Missions/         Mission, Disruption, MissionBuilder
│   ├── Content/          JSON DTOs, HeroFactory, MissionFactory
│   └── Dispatching/      DispatchGame (facade), success rules, commands, results,
│                         checkpoints (save data), radar geometry
├── UnityAdapter/         Nobet.Unity.asmdef: the interface (uGUI, built entirely from code)
│   ├── DispatchController, ShellMenus (main/pause menus), CheckpointStore (save file), ContentLoader
│   ├── Map/              Istanbul map (IstanbulMap, MapTextureBuilder, SeaGridContinuation)
│   └── UI/               UiKit, Localization (EN/TR), StatRadar, CardPresentation, ResultCardFlip,
│                         OutcomePuck, CallMarkerHover, CoffeeGlyph, MenuGlyphs, Labels
├── Editor/               Menu: Night Shift → Create main scene / Build for Windows; menu art import
├── Tests/                EditMode NUnit tests (44 tests)
└── Resources/
    ├── Content/          heroes.json, campaign.json, localization.json
    ├── Portraits/        card art (<id>.png, <id>_yarali.png, <id>_super.png)
    ├── Menu/             main menu and ending art
    └── Fonts/            UI font (not in the repository, see the note below)
tools/verification/       Headless checks: core tests, 1,000 simulated campaigns, save and localization checks
reports/                  Course report, architecture notes, ADRs and validation results
```

### Design patterns used

| Pattern | Type | Where | Why |
|---|---|---|---|
| **Factory Method** | Creational | `ContentFactory<TDef,T>` → `HeroFactory`, `MissionFactory` | The creation workflow (validate → build) is fixed, and each subclass decides what to build. Creating objects from data files happens in one place. |
| **Builder** | Creational | `MissionBuilder` | A mission has many optional parts (disruption, notes, flags, chance cap, coordinates). The builder gives readable construction and validation in a single place. |
| **Facade** | Structural | `DispatchGame` | The UI talks to a single class. The cooperation of factories, commands, strategies, states and synergies stays hidden behind it. |
| **Strategy** | Behavioral | `ISuccessCalculator`, `ITeamStatAggregator`, `ITrait`, `IRandomSource` | The success formula, the team aggregation rule and hero traits can each be changed independently. |
| **State** | Behavioral | `IHeroCondition` (Available / Deployed / Resting / Injured / Demoralized), `CardState` | Each state's transition rules live in its own class instead of one large `switch`. |
| **Command** | Behavioral | `AssignHeroCommand`, `UnassignHeroCommand`, `UseCoffeeCommand`, `CommandHistory` | Planning actions are logged and can be undone through the core API (no undo button in the UI yet). |
| **Observer** | Behavioral | `DispatchGame.PhaseChanged / TeamChanged / MissionResolved`, `Hero.Changed` | The core does not know the UI. The UI subscribes to events and refreshes itself. |

## Gameplay rules (summary)

- **5 stats (0–10):** Strength, Speed, Intelligence, Speech, Endurance (in Turkish: Güç, Hız, Zeka, Konuşma, Dayanıklılık). In code and JSON: `force`, `speed`, `intellect`, `charisma`, `grit`.
- **Team strength:** For each stat, the best hero's value is added to half of every other hero's value (diminishing returns), up to 10.
- **Success chance:** How much of the mission's requirements the team covers (coverage %), plus the synergy bonus, limited by the mission's cap. If the team meets **every** requirement, the chance is 100% (the cap does not apply); if it covers none of them, the chance is 0%.
- **Disruption:** A choice in the middle of a mission. The best-suited hero on the team makes the check automatically. Success gives the team +1 to every stat for the rest of the mission; failure gives −1. Some options also injure the handler on failure.
- **Fatigue:** A hero who returns from a mission rests for 1 call (heroes in super mode do not rest). A hero who returns from a failed mission is injured and is out for 2 calls. Hero traits change these rules (see the table above). **Coffee** (2 cups) brings a resting hero back to duty immediately.
- **When no one is left:** All resting heroes can be called back as "overtime" at a cost of +25 stress. If everyone is injured, the call is missed and the story continues.
- **Stress:** Every mission adds stress, and heroes who sit out recover. Stress of 70 or more gives −1 to every stat.
- **XP / levels:** Each level grants 1 stat point.
- **Super mode:** 3 successful missions in a row unlock a hero-specific bonus. It ends at the first failure.
- **Synergy:** Pairs who succeed together gain levels (+5% per level, up to 3).

## Running the project

1. Unity Hub → **Add** → this folder (Unity **6000.5.0f1**).
2. Open the `Assets/Scenes/Main.unity` scene and press **Play**.
3. To run the tests: **Window → General → Test Runner → EditMode → Run All**. The headless checks can also be run without opening the editor: `tools/verification/Run-CoreChecks.ps1` (the project must have been opened in Unity once).
4. To build: top menu **Night Shift → Windows için derle** (Build for Windows) → `Builds/Windows/NightShift.exe`.

> **Font note:** The UI font (`Resources/Fonts/Interface.ttf`) is licensed by Microsoft, so it is not included in the repository.
> If the file is missing, the game automatically falls back to Unity's built-in font and works as normal.

## Adding or changing content

- **Heroes:** `Resources/Content/heroes.json`. Stat fields: `force`, `speed`, `intellect`, `charisma`, `grit`.
  Super mode: `superName`, `superDescription`, `superStats`.
  Trait ids: `thrusters`, `ice_regeneration`, `ghost_remote`, `wolf_spirit`, `stellar_energy`, `remote`, `courier`, `intuition`, `shield`, `calming`, `rewind`.
- **Mission chain:** `Resources/Content/campaign.json`. Missions are linked with `next`, react to story flags with `conditionals`, and `lat`/`lon` set their position on the map.
- **Translations:** `Resources/Content/localization.json`. Turkish is the source text; each entry pairs a Turkish string (`tr`) with its English translation (`en`).
- **Card art:** `Resources/Portraits/<portrait>.png`, `<portrait>_yarali.png` (injured), `<portrait>_super.png` (PNG, 3:4 portrait). No code changes are needed.
- **Menu art:** `Resources/Menu/start.png`, `ending_good.png`, `ending_mixed.png`, `ending_bad.png`.

## Submission documentation
See reports/README.md for the course report, reports/ARCHITECTURE.md for the component diagram, reports/VALIDATION.md for executed checks and limitations, and reports/RELEASE-CHECKLIST.md for final acceptance steps.
