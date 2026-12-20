# Night Shift — Hero Dispatch Management System

A map-based team management game in which you play the operator of a hero dispatch center on the night shift in Istanbul.
Built with Unity as the term project for the *Software Design & Architecture* course.

> **Inspiration:** The core gameplay loop is inspired by the dispatch mechanic of AdHoc Studio's *Dispatch*
> (a call comes in, a team is chosen, and the success chance is calculated from how well their stats match).
> The characters, story, mission chain, rules, map and interface are original to this project. No code, art or text from the original game was used.
> The in-game text is in Turkish.

## The game

- **Map:** The top two-thirds of the screen show Istanbul, from Beylikdüzü–Arnavutköy in the west to Üsküdar–Kadıköy in the east. Calls appear on the map as pulsing markers, and the team travels from headquarters in Gayrettepe to the incident.
- **Mission chain (5 calls):** Marmaray Sirkeci → Haydarpaşa Port → Grand Bazaar → Alibeyköy Dam → Maiden's Tower. The outcome of each mission changes the difficulty and briefing of the missions that follow. There are three possible endings.
- **Roster (5 heroes):** Shown as cards in the bottom third of the screen. A card shows only the hero's picture; stats are in the **Personnel File** that opens when you click a card.
- **Card states:** Every hero has three cards:
  - **Normal**
  - **Injured:** after a failed mission, until the injury heals
  - **Super:** after 3 successful missions in a row, until the next failure

| # | Hero | Status | Trait | Super mode |
|---|---|---|---|---|
| 1 | KARA YILDIZ | ✅ All 3 cards ready | Rocket Thrust: +2 on Force and Speed checks during disruptions | Full Thrust: Force +2, Speed +2, Intellect +1 |
| 2 | DR. BUZ | ✅ All 3 cards ready | Ice Regeneration: rests one mission less | Ice Giant: Force +3, Grit +2 |
| 3 | DEVRE | ⏳ Placeholder | Remote Link | Default (+1 to all) |
| 4 | RÜZGÂR | ⏳ Placeholder | No Stopping | Default (+1 to all) |
| 5 | PUSULA | ⏳ Placeholder | Intuition | Default (+1 to all) |

## Design summary

**Problem:** Managing a chain of connected crisis calls with a small team that gets tired.

**Main use cases**
1. The operator clicks a call on the map and reviews its requirements.
2. The operator checks the heroes' personnel files and builds a team from the available heroes, up to the call's capacity (with undo).
3. The operator sends the team. During the mission, they choose how to react to a **disruption**.
4. The debrief shows XP, level-ups, stress, injuries, super mode and synergy progress, and the operator spends stat points.
5. Each mission's outcome (a story flag) affects the missions that follow. After 5 calls, one of three endings is shown.

**Key quality attributes**
- **Modifiability / reusability:** The game rules live in a core that does not depend on Unity. The same core can be moved to another game, a console app or a web API.
- **Extensibility:** New heroes, traits or missions can be added without changing existing code. Content lives in JSON files, and traits are separate classes.
- **Testability:** Randomness is injected (`IRandomSource`), so every rule can be verified with unit tests.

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
│   └── Dispatching/      DispatchGame (facade), success rules, commands, results
├── UnityAdapter/         Nobet.Unity.asmdef: the interface (uGUI, built entirely from code)
│   ├── Map/              Istanbul map (IstanbulMap, MapTextureBuilder, SeaGridContinuation)
│   └── UI/               UiKit, StatRadar (radar chart), CardPresentation (card effects), Labels
├── Editor/               Menu: Night Shift → Create main scene / Build for Windows
├── Tests/                EditMode NUnit tests (23 tests)
└── Resources/
    ├── Content/          heroes.json, campaign.json  ← heroes and mission chain
    ├── Portraits/        card art (<id>.png, <id>_yarali.png, <id>_super.png)
    └── Fonts/            UI font (not in the repository, see the note below)
```

### Design patterns used

| Pattern | Type | Where | Why |
|---|---|---|---|
| **Factory Method** | Creational | `ContentFactory<TDef,T>` → `HeroFactory`, `MissionFactory` | The creation workflow (validate → build) is fixed, and each subclass decides what to build. Creating objects from data files happens in one place. |
| **Builder** | Creational | `MissionBuilder` | A mission has many optional parts (disruption, notes, flags, chance cap, coordinates). The builder gives readable construction and validation in a single place. |
| **Facade** | Structural | `DispatchGame` | The UI talks to a single class. The cooperation of factories, commands, strategies, states and synergies stays hidden behind it. |
| **Strategy** | Behavioral | `ISuccessCalculator`, `ITeamStatAggregator`, `ITrait`, `IRandomSource` | The success formula, the team aggregation rule and hero traits can each be changed independently. |
| **State** | Behavioral | `IHeroCondition` (Available / Deployed / Resting / Injured), `CardState` | Each state's transition rules live in its own class instead of one large `switch`. |
| **Command** | Behavioral | `AssignHeroCommand`, `UnassignHeroCommand`, `UseCoffeeCommand`, `CommandHistory` | Planning actions can be undone and are logged. |
| **Observer** | Behavioral | `DispatchGame.PhaseChanged / TeamChanged / MissionResolved`, `Hero.Changed` | The core does not know the UI. The UI subscribes to events and refreshes itself. |

## Gameplay rules (summary)

- **5 stats:** Force, Speed, Intellect, Charisma, Grit (0–10). In game: Güç, Hız, Zeka, Konuşma, Dayanıklılık.
- **Team strength:** For each stat, the best hero's value is added to half of every other hero's value (diminishing returns), up to 10.
- **Success chance:** How much of the mission's requirements the team covers (coverage %), plus the synergy bonus and the disruption effect. Limited by the mission's cap.
- **Disruption:** A choice in the middle of a mission. The best-suited hero on the team makes the check automatically. The result raises or lowers the success chance, and some options risk injury.
- **Fatigue:** A hero who returns from a mission rests for 1 call. A hero who returns from a failed mission is injured and is out for 2 calls. **Coffee** (2 cups) brings a resting hero back to duty immediately.
- **When no one is left:** All resting heroes can be called back as "overtime" at a cost of +25 stress. If everyone is injured, the call is missed and the story continues.
- **Stress:** Every mission adds stress, and heroes who sit out recover. Stress of 70 or more gives −1 to every stat.
- **XP / levels:** Each level grants 1 stat point.
- **Super mode:** 3 successful missions in a row unlock a hero-specific bonus. It ends at the first failure.
- **Synergy:** Pairs who succeed together gain levels (+5% per level, up to 3).

## Running the project

1. Unity Hub → **Add** → this folder (Unity **6000.5.0f1**).
2. Open the `Assets/Scenes/Main.unity` scene and press **Play**.
3. To run the tests: **Window → General → Test Runner → EditMode → Run All**.
4. To build: top menu **Night Shift → Windows için derle** (Build for Windows) → `Builds/Windows/NightShift.exe`.

> **Font note:** The UI font (`Resources/Fonts/Interface.ttf`) is licensed by Microsoft, so it is not included in the repository.
> If the file is missing, the game automatically falls back to Unity's built-in font and works as normal.

## Adding or changing content

- **Heroes:** `Resources/Content/heroes.json`. Stat fields: `force`, `speed`, `intellect`, `charisma`, `grit`.
  Super mode: `superName`, `superDescription`, `superStats`.
  Trait ids: `thrusters`, `ice_regeneration`, `remote`, `courier`, `intuition`, `shield`, `calming`, `rewind`.
- **Mission chain:** `Resources/Content/campaign.json`. Missions are linked with `next`, react to story flags with `conditionals`, and `lat`/`lon` set their position on the map.
- **Card art:** `Resources/Portraits/<portrait>.png`, `<portrait>_yarali.png` (injured), `<portrait>_super.png` (PNG, 3:4 portrait). No code changes are needed.

## Submission documentation
See reports/README.md for the course report, reports/ARCHITECTURE.md for the component diagram, reports/VALIDATION.md for executed checks and limitations, and reports/RELEASE-CHECKLIST.md for final acceptance steps.
