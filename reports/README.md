# Project report: Software Design and Architecture

Copy this file (and this whole `reports/` folder) into your own project repository at
`<your-repo>/reports/README.md`, and fill it out as your project progresses. Replace each
`--- answer here ---` placeholder with your actual answer: don't rename headings or remove
questions, since this file may be scraped/validated automatically.

For any question asking for a screenshot or diagram, save the image under `reports/figures/` and
reference it as:

```markdown
![description](figures/<image>.png)
```

## Overall project checklist

This checklist is *exhaustive*: nobody is expected to check every box. See the module-tagged
checklist on the [Projects page](../pages/projects.md) for the full list; this is a condensed
version for quick reference while filling out the report.

* [x] Repository scaffolded, SOLID refactor documented, patterns applied (M1-M4, Sprint A)
* [x] Architectural style chosen and justified (M5)
* [x] Domain model and service decomposition documented (M6, M7)
* [ ] Resilience patterns applied to at least one call (M8)
* [x] Architecture Decision Records written (M9)
* [x] Quality attribute evaluated and a refactor made in response (M10)
* [x] Report filled out and submitted (Sprint B)

## Group information

### Question 1: Group members

> List the group number and the student/member ID for each team member.

Individual project (approved by the instructor), so there is no group number.

| Name | Student ID | GitHub |
|---|---|---|
| Alparslan Çobankara | 230504019 | [Earendil-l](https://github.com/Earendil-l) |

Project: **Night Shift — Hero Dispatch Management System**, a Unity game in which the player runs the night shift of a hero dispatch centre in Istanbul.
Repository: <https://github.com/Earendil-l/night-shift> · Playable Windows build: [Release v1.0](https://github.com/Earendil-l/night-shift/releases/tag/v1.0)

![Main menu](figures/screen-main-menu.jpg)

### Question 2: Third-party frameworks

> Did you use any open-source frameworks or libraries not covered in the course? Which ones, and
> how did they help?
>
> _Recommended length: 0-200 words._

- **Unity 6 (6000.5.0f1)** is the game engine. It renders the game, handles input and builds the Windows executable. It is not open source, but it is free for students.
- **Unity uGUI** (`com.unity.ugui`) draws the whole interface. I build every panel from code instead of hand-placing objects in the editor, so the UI can be changed by editing a C# file.
- **Unity Test Framework / NUnit** (`com.unity.test-framework`) runs the 44 EditMode unit tests on the game core.
- **Unity JsonUtility** loads heroes, missions, translations and save files from JSON.

I did not add any other libraries. The game rules are plain C#, so the same core also compiles with the Mono C# compiler that ships with Unity. I used that for checks outside the editor (`tools/verification`).

## Structure and design principles (Modules 1-2)

### Question 3: Package structure

> How is your codebase organized into packages/modules? What was the reasoning behind that
> structure?
>
> _Recommended length: 100-200 words._

The code is split into four assemblies (Unity's `.asmdef` modules) under `Assets/Nobet/`. `Nobet` was the project's first working title.

| Assembly | Contents | May reference |
|---|---|---|
| `Nobet.Core` | `Stats`, `Heroes`, `Missions`, `Content` (DTOs and factories), `Dispatching` (facade, rules, commands, results, checkpoints) | nothing (`noEngineReferences: true`) |
| `Nobet.Unity` | `UnityAdapter`: controller, menus, save store, content loader, `Map/`, `UI/` (localization, radar chart, card animations) | Core, Unity |
| `Nobet.Editor` | scene setup and Windows build menu | Core, Unity, UnityEditor |
| `Nobet.Tests` | NUnit tests of the core | Core |

Content is data, not code. It lives in `Resources/Content/*.json`, and card art lives in `Resources/Portraits`.

The reasoning is simple. The rules of the game, such as how a team's chance is calculated or when a hero gets injured, change for different reasons than the way they are drawn on screen. Because the core assembly is not allowed to reference UnityEngine, the compiler enforces this boundary for me: the rules cannot accidentally depend on a button or a texture. They can be tested without starting Unity, and I want to reuse this core in a later game.

### Question 4: SOLID in practice

> Describe one place where you deliberately applied a SOLID principle (or refactored toward one).
> Include a short before/after comparison.
>
> _Recommended length: 150-300 words._

**Open/Closed principle: hero traits.** Each hero has a trait, a small class implementing `ITrait` (also a Strategy). At first, a trait could give only one flat bonus to every check during a "disruption" (the sudden event in the middle of a mission):

```csharp
// Before
public interface ITrait { int DisruptionBonus { get; } /* ... */ }
// in DispatchGame:
int value = hero.EffectiveStats[option.Stat] + hero.Trait.DisruptionBonus;
```

Then I designed BLACK STAR, whose leg rockets help only with **Strength and Speed** checks. With the old interface I would have had to put an `if (hero.Id == "karayildiz" && ...)` inside `DispatchGame`, and every future hero like this would have meant editing the facade again.

I refactored the extension point instead:

```csharp
// After
public interface ITrait { int DisruptionBonusFor(StatType stat); /* ... */ }
public abstract class TraitBase : ITrait {
    public virtual int DisruptionBonus => 0;
    public virtual int DisruptionBonusFor(StatType stat) => DisruptionBonus; // old behaviour kept
}
public sealed class ThrusterTrait : TraitBase {
    public override int DisruptionBonusFor(StatType stat) =>
        stat == StatType.Force || stat == StatType.Speed ? 2 : 0;
}
// in DispatchGame:
int value = hero.EffectiveStats[option.Stat] + hero.Trait.DisruptionBonusFor(option.Stat);
```

Now a trait that fits an existing hook needs no change in the facade. Later I added Ghost, Demon Wolf and Super Nova. Their traits (`GhostRemoteTrait`, `WolfSpiritTrait`, `StellarEnergyTrait`) are new classes plus one line each in `TraitCatalog`. They also needed two new general hooks in `ITrait` (`FailureCondition` and `ModifyInjuryLength`), which `DispatchGame` now calls, so the facade did get a small change. It still contains no `if` for a specific hero. Existing traits kept working because `TraitBase` maps the new method to the old one. The test `ThrusterTrait_HelpsOnlyForceAndSpeed` protects this behaviour.

The same idea, the **Dependency Inversion principle**, is used for randomness: `DispatchGame` depends on `IRandomSource`, not on `System.Random`. That lets tests force a success or a failure (see `SOLID-example.md`).

## Design patterns (Modules 3-4)

### Question 5: Creational or structural patterns

> Which creational or structural patterns did you use, and what problem did each one solve in
> your system? If you considered one and decided against it, say why.
>
> _Recommended length: 150-300 words._

- **Factory Method:** `ContentFactory<TDef, TProduct>` → `HeroFactory`, `MissionFactory`.
  - Heroes and missions come from JSON. Every product goes through the same steps: validate the definition, build the object, then apply extras.
  - The base class fixes that workflow, and each subclass decides what it builds. For example, `MissionFactory` applies story-flag conditionals, so a mission becomes harder if an earlier one failed.
  - Creation logic is therefore in one place instead of being spread over the UI.
- **Builder:** `MissionBuilder`.
  - A mission has many optional parts: map coordinates, briefing notes, a disruption with several options, success and failure flags, a chance cap and difficulty adjustments.
  - A constructor with 15 parameters would be unreadable. The builder makes construction read like a sentence (`new MissionBuilder(id).Titled(..).At(..).Requiring(..).WithDisruption(..).Build()`) and validates everything once, in `Build()`.
- **Facade:** `DispatchGame`.
  - The UI talks to one class only: `Start`, `ToggleHero`, `Undo`, `Dispatch`, `ResolveDisruption`, `Continue`, `CaptureCheckpoint`.
  - Behind it, factories, commands, strategies, hero states and the synergy tracker work together, and the UI never touches them directly.
  - This is also what made a second client possible: the text client in Question 15 uses the same facade.

**Considered and rejected:** a **Singleton** game manager. Unity projects often use one, but it would have made the core depend on global state and made tests share state. Instead, `DispatchGame` is created and passed in explicitly.

### Question 6: Behavioral patterns

> Which behavioral patterns did you use, and what problem did each one solve?
>
> _Recommended length: 150-300 words._

- **Strategy:** `ISuccessCalculator`, `ITeamStatAggregator`, `IRandomSource`, `ITrait`.
  - Balancing the game means changing formulas often. How a team's stats are combined (best hero plus half of the others), how coverage becomes a chance, and what each hero's trait changes are all swappable objects.
  - For example, `CoverageSuccessCalculator` was changed this week (full coverage now gives 100%) without touching any caller.
- **State:** `IHeroCondition` with `AvailableCondition`, `DeployedCondition`, `RestingCondition`, `InjuredCondition` and `DemoralizedCondition`.
  - Each state decides whether the hero can be sent and what happens when a mission passes without them (`OnMissionPassed`). For example, Resting(2) becomes Resting(1) and then Available.
  - This replaced a growing `switch` on an enum. Adding "Demoralized" for Ghost was one new class.
  - Note: `CardState` (Normal/Injured/Super) is only a display enum derived from these states, not a State pattern itself.
- **Command:** `AssignHeroCommand`, `UnassignHeroCommand`, `UseCoffeeCommand` and `CommandHistory`.
  - Team changes and the use of coffee are command objects. Each one knows how to execute and undo itself, and the history is cleared when the team is dispatched. `Undo()` is available in the core; the current UI has no undo button yet, so the player removes a hero with "Remove from team".
- **Observer:** `PhaseChanged`, `TeamChanged` and `MissionResolved` on `DispatchGame`, plus `Hero.Changed`.
  - The core cannot know about Unity, so it only raises events. `DispatchController` subscribes and redraws the map, the cards and the panels. The same events would let another front end, such as a web page, react without any change to the core.

## Architectural style (Module 5)

### Question 7: Architectural style

> Which architectural style did you choose (layered, event-driven, microservices, or another)?
> What quality attributes drove that choice, and what did you give up to get them?
>
> _Recommended length: 200-300 words._

I chose **Ports and Adapters (hexagonal architecture)** inside a single desktop application.

- **The hexagon:** `Nobet.Core` holds all game rules.
- **Driving port:** the `DispatchGame` facade, the API that a user interface calls.
- **Driven ports:** `IRandomSource` and the content DTOs (`HeroDef`, `MissionDef`, `CampaignDef`, `GameCheckpoint`), through which the core receives randomness, content and saved state.
- **Adapters:** `Nobet.Unity` is the real adapter. It reads JSON and PNG files, draws the map and cards, translates text and writes the save file. The console text client I wrote for evaluation is a second adapter on the same ports.

The quality attributes that drove the choice:

1. **Modifiability and reusability.** I want to reuse the dispatch system in a later game, and the UI was redesigned several times: a list UI, then a map UI, then glass panels, a radar chart and animated cards. None of these redesigns changed the rules.
2. **Testability.** Rules can be tested deterministically without a renderer. 44 tests and a 1,000-campaign simulation run against the core.
3. **Extensibility of content.** New heroes and missions are JSON plus, at most, a new trait class.

What I gave up:

- **More code to maintain:** separate DTOs, mapping code in factories, and interfaces that a "just put it in a MonoBehaviour" approach would not need.
- **No Unity conveniences in the rules:** I cannot use `ScriptableObject`, Unity serialization or coroutines there, so save data is copied into plain classes by hand.
- **Thin presentation, more wiring:** some feedback, such as animations, has to be reconstructed in the adapter from events instead of being driven directly by the rules.

I did not choose microservices or a client-server design; see Question 9 and ADR 002.

## Domain-driven design (Module 6)

### Question 8: Domain model

> Describe your domain model. Did you identify more than one bounded context? If yes, what is the
> boundary between them?
>
> _Recommended length: 150-300 words._

**Ubiquitous language** (used in the code, the UI and this report):

- **Operator:** the player.
- **Hero:** a member of the roster.
- **Call / Mission:** an incident on the map.
- **Team:** the heroes selected for a call, limited by the call's slots.
- **Requirements:** a mission's needs on the five stats: Strength, Speed, Intelligence, Speech, Endurance.
- **Coverage / Chance:** how well the team matches the requirements, and the resulting success chance.
- **Disruption:** a mid-mission choice.
- **Condition:** resting, injured or demoralized.
- **Stress, XP, Synergy, Super mode, Story flag, Checkpoint.**

**Core model:**

- `Hero` is an entity with an identity, `BaseStats`, `Condition`, `Stress`, `Xp` and a success streak.
- `StatBlock` is an immutable **value object**: adding or clamping returns a new block.
- `Mission` is built once and is read-only during a call.
- `TeamSelection` is the planning aggregate; changes go through commands.
- `MissionResult` with its `HeroReport`s records what happened.
- `SynergyTracker` remembers which pairs succeeded together.

**Bounded context: Dispatch.** Three internal responsibilities:

1. **Dispatch** (the core): the rules above.
2. **Content authoring:** heroes, missions and translations written as JSON by a designer. Its definitions (`HeroDef`, `MissionDef` with string stat names) differ from the runtime model. Factories validate and translate them into `Hero` and `Mission` objects. This is a data-mapping boundary, not evidence of a separate bounded context.
3. **Presentation and persistence** (adapter): localization, the map and the save file. The save file has its own format (`GameCheckpoint`), and `DispatchGame.RestoreCheckpoint` validates it before rebuilding domain objects.

These are technical modules within one Dispatch bounded context. DTOs and validation separate responsibilities; presentation and persistence are adapter concerns, not separate business domains.

## Microservices (Module 7)

### Question 9: Service decomposition

> Is your system one service or several? If several, how did you decide the boundaries? If one,
> explain why splitting it further would not have helped.
>
> _Recommended length: 150-300 words._

Night Shift is **one application, one process**. That is a deliberate decision, recorded in `adr/002-single-process.md`.

I did look at what a split would look like. The obvious candidates were a "content service" that serves heroes and missions, a "dispatch service" that resolves missions, and a "save service". Splitting would not help for these reasons:

- **One user, one machine.** It is a single-player game played offline. There is no load to scale independently and no other team to deploy independently.
- **Chatty, synchronous workflow.** Every click in planning (add a hero, remove a hero, preview the chance) needs an immediate answer from the rules. Over a network, each of these becomes a remote call that can fail or be slow, which hurts the experience the game depends on.
- **Shared consistency.** A mission result changes hero conditions, stress, XP, synergy and story flags at the same moment. Across services this would need distributed transactions or eventual consistency for something that is a few lines in one process.
- **Operational cost.** Servers, deployment and monitoring would be more work than the whole game, with no benefit to the player or to the grade-relevant design goals.

What I kept from service thinking is **logical boundaries**: separate assemblies, a single facade as the API, and DTOs at the edges. If the game ever needed an online leaderboard or shared campaigns, `DispatchGame` already has an API-shaped surface that could be wrapped in a service, and ADR 002 says a new decision would be needed then.

### Question 10: API design

> How do your services (or your service and its clients) communicate? Describe the API contract
> for at least one endpoint.
>
> _Recommended length: 100-200 words._

Clients communicate with the core in-process, through the `DispatchGame` facade (commands and queries) and its events (notifications). There are two clients: the Unity UI and the evaluation text client.

**Contract of `Dispatch()`**, the "send the team" endpoint:

| | |
|---|---|
| **Precondition** | `Phase == Planning` and at least one hero in the team (`CanDispatch`). Clients check `CanDispatch`; calling it otherwise throws `InvalidOperationException`. |
| **Input** | none. The team was built earlier with `ToggleHero(hero)`, which returns `false` if the hero is unavailable or the team is full. |
| **Effect** | The command history is committed (no more undo). Team members become `Deployed`. The chance is calculated by the `ISuccessCalculator`. |
| **Next state** | `Phase = Disruption` if the mission has a mid-mission event, otherwise the mission is resolved and `Phase = Debrief`. |
| **Output / events** | `PhaseChanged(newPhase)`. On resolution, `MissionResolved(MissionResult)`, which contains success, roll, chance breakdown and per-hero XP, stress, injury and super changes. |

Related queries: `PreviewChance()` returns the same `SuccessBreakdown` without committing anything, and `PreviewDisruption()` lists each option with its best hero and chance.

## Distributed systems and resilience (Module 8)

### Question 11: Resilience patterns

> Where did you apply a retry, timeout, or circuit breaker? What failure was it protecting
> against?
>
> _Recommended length: 100-200 words._

There are no inter-service or network calls, so I did **not** add a retry, timeout or circuit breaker just to tick a box. A retry would have nothing to retry against. I left that checklist item unchecked.

The one external dependency is the **disk**: the save file and the content files. I protected it with resilience ideas that fit local I/O (`CheckpointStore`):

- **Atomic write:** a checkpoint is written to a temporary file, then swapped in with `File.Replace`. This reduces partially written save risk; recovery is not guaranteed after every crash, power loss or storage failure.
- **Fallback:** the previous save is kept as `.bak`. On load, if the main file is missing, unreadable, from another version or fails validation, the game falls back to the backup. If that fails too, "Continue" is simply disabled; the game does not crash.
- **Validation before use:** `RestoreCheckpoint` checks hero count, mission order, stat ranges and conditions, and rejects anything inconsistent.
- **Graceful degradation:** a missing portrait shows a placeholder, and a missing UI font falls back to Unity's built-in font.

### Question 12: Consistency trade-offs

> Did any part of your system have to choose between consistency and availability? How did you
> resolve it?
>
> _Recommended length: 0-200 words. Skip if not applicable._

There is no distributed data, but saving had a small version of this trade-off. The game could save **at any moment**, which is highly "available": the player never loses a click. Or it could save **only at consistent points**.

I chose **consistency**. A checkpoint is taken only at mission boundaries: after a result has been fully applied (XP, stress, conditions, flags, synergy), when stat points are spent, and at the start of the campaign. `CaptureCheckpoint` throws if it is called during a mission. The cost is that a team the player was building, but had not sent, is lost when they quit. Because of this choice, a save can never contain a half-resolved mission, for example a hero marked deployed whose mission never finished.

## Architecture documentation (Module 9)

### Question 13: Architecture Decision Records

> Include at least one Architecture Decision Record (context, decision, consequences) for a real
> trade-off your group made.

All ADRs are in [`reports/adr/`](adr/): 001 engine-independent core, 002 single process, 003 localization. The main one:

**ADR 001: Keep the game rules independent of Unity**

- **Status:** accepted, implemented.
- **Context:** The rules (chance calculation, injuries, rest, stress, super mode, story flags) must be repeatable in tests. The UI was going to change many times; it did, from a list to a map, then glass panels, a radar chart and card animations. I also want to reuse the dispatch system in another game. In a typical Unity project, rules live inside MonoBehaviours and are tied to scenes.
- **Decision:** Put every rule in `Nobet.Core`, with `noEngineReferences: true` in its assembly definition. The Unity adapter supplies input, content (as DTOs), randomness (`IRandomSource`) and presentation. The core reports changes only through events.
- **Consequences:**
  - (+) The rules compile and run outside Unity: 44 NUnit tests, a 1,000-campaign simulation and the AI play-test text client.
  - (+) Several complete UI redesigns needed no rule changes.
  - (−) Extra code: DTOs, factories and mapping for save files.
  - (−) Unity features such as ScriptableObjects cannot be used in the rules.
  - (−) Visual behaviour still needs separate manual and automated screenshot checks.

### Question 14: Architecture diagram

> Include a C4-style (or equivalent) diagram of your overall system architecture and explain the
> steps in it.
>
> _Recommended length: 200-400 words + diagram._

**Level 1 + 2 (context and containers):**

![C4 system context and containers](figures/c4-containers.png)

**Level 3 (components, Ports & Adapters):**

![C4 components](figures/c4-components.png)

**What happens during one call (steps):**

1. **Start.** `ContentLoader` reads `heroes.json` and `campaign.json` into DTOs. `DispatchGame.FromContent` uses `HeroFactory` and `MissionFactory` (with `MissionBuilder`) to create validated `Hero` and `Mission` objects. If a checkpoint exists and the player presses Continue, `CheckpointStore` loads it and `RestoreCheckpoint` rebuilds the state.
2. **A call appears.** The core sets `Phase = Planning` and raises `PhaseChanged`. `DispatchController` reacts by putting a pulsing marker on the Istanbul map.
3. **Planning.** The player opens the call and the heroes' personnel files and adds heroes. Each click becomes `ToggleHero`, which runs an `AssignHeroCommand` through `CommandHistory`, so the core can undo it. `TeamChanged` makes the UI redraw the radar chart, which shows the team's stats against the requirements, and the chance (`PreviewChance`, computed by the Strategy objects).
4. **Dispatch.** `Dispatch()` commits the commands. Each hero's `IHeroCondition` becomes Deployed (State). The UI animates the team travelling from headquarters in Gayrettepe.
5. **Disruption.** The player picks an option. The best-suited hero makes the check, with the trait's `DisruptionBonusFor` and an `IRandomSource` roll. The team gets +1 or −1 on every stat for the rest of the mission.
6. **Resolution.** The core rolls for the mission and builds a `MissionResult`. It then updates XP, stress, conditions (rest, injury or demoralized), super mode, synergy and story flags, and raises `MissionResolved`. The UI flips the result card and shows the debrief; the card art switches to injured or super through `PortraitProvider`.
7. **Checkpoint.** `CaptureCheckpoint` produces a DTO, and `CheckpointStore` writes it atomically.
8. **Next call.** `Continue()` loads the next mission. Story flags may make it harder. After five calls an ending is chosen: good, mixed or bad.

The diagrams also show that the core has no arrow toward Unity. The text client (grey) reaches the core through the same facade, which is the proof that the port is real.

## Quality evaluation and refactoring (Module 10)

### Question 15: Quality attribute scenario

> State one quality attribute scenario you evaluated your design against (for example: "the
> system should handle a 10x traffic spike without manual intervention"). What did the evaluation
> find?
>
> _Recommended length: 150-300 words._

**Scenario (availability of play / robustness):**

| Part | Value |
|---|---|
| Source | the player, making any sequence of legal choices, good or bad |
| Stimulus | the roster runs out: every hero is resting or injured when a new call arrives |
| Environment | normal play, any of the five calls |
| Artifact | `DispatchGame` (planning phase) |
| Response | the game always offers a legal action, so the campaign can continue to one of the three endings |
| Measure | 0 soft-locks in 1,000 simulated campaigns and in automated full playthroughs |

**How I evaluated it:** Because the core is engine-free, I could drive it without the UI.

1. An automated playthrough mode (`-nobetShots`) plays the real Windows build to the end and saves screenshots.
2. A simulation runs 1,000 campaigns with real content and different random seeds.

**What it found:** The first automated playthrough got **stuck**. After a few failures, all five heroes were resting or injured, and planning required at least one available hero. The player had no legal action: a soft-lock. A human tester might not have found this quickly, because it needs an unlucky streak.

After the refactor in Question 16, the same checks give 1,000 of 1,000 campaigns finishing all five calls, with 44 of 44 unit tests passing. Two of the tests (`RecallResting_UnlocksPlayerWhenEveryoneIsResting` and `Forfeit_FailsCallWhenEveryoneIsInjured`) now protect the scenario.

**Second evaluation (playability).** I also ran four AI play-testers with different player profiles (2 Turkish, 2 English) through a text client built on the same facade. They reported no crash or soft-lock, but said the game is too easy. Balancing is documented as future work.

![Injured card state](figures/screen-injured-card.jpg)

### Question 16: Refactor driven by the evaluation

> Describe a refactor you made as a direct result of that evaluation.
>
> _Recommended length: 100-200 words._

I added two fail-safe operations to the facade, as part of its API instead of as special cases in the UI:

```csharp
public bool NoOneAvailable  => Phase == GamePhase.Planning && Team.Count == 0 && Heroes.All(h => !h.IsAvailable);
public bool CanRecallResting => NoOneAvailable && Heroes.Any(h => h.Condition is RestingCondition);
public int  RecallResting();       // "overtime": every resting hero returns, +25 stress each
public bool CanForfeit => NoOneAvailable && !CanRecallResting;
public MissionResult Forfeit();    // nobody can go: the call is missed, counts as a failure, story continues
```

Thanks to the State pattern, `RecallResting` only had to set resting heroes to `AvailableCondition`; injured heroes stay injured. Thanks to the Observer pattern, the UI change was small: when `NoOneAvailable` is true, the call panel shows "Overtime" or "Miss the call" instead of an empty team.

Recall has a price (stress) and forfeit counts as a failure, so the fix keeps the game's tension. The design lesson was that "the player can always act" is a rule of the domain, so it belongs in the core, where tests can prove it. That is exactly what the two new tests do.

## Overall discussion

### Question 17: Struggles

> What were the biggest struggles in the project, and how did you address them?
>
> _Recommended length: 200-400 words._

1. **Keeping the core engine-free while the game grew.** Every new feature (super mode, saves, localization) was tempting to put directly into Unity code. For saving, for example, Unity's serializer would have been easiest. I kept the rule: the core only gets plain classes (`GameCheckpoint`), and the adapter does the file work. It cost extra code but kept the tests and the text client possible.
2. **The map.** I wanted a map-centred UI showing Istanbul from Beylikdüzü to Kadıköy. Drawing coastlines, lakes and the Bosphorus from latitude and longitude coordinates, and keeping them aligned with the sea grid at different screen sizes, took many iterations.
3. **The soft-lock** described in Questions 15 and 16. I only found it because the game could be played automatically, which convinced me of the value of testability.
4. **Turkish text.** `ToUpper()` turned "çağrı" into "ÇAĞRı" and "yaralı" into "YARALı". I fixed it with the `tr-TR` culture. Later, adding English, a naive find-and-replace translation could translate parts of words. The translation table now matches longest fragments first and never re-translates its own output.
5. **Tooling.** Unity locks a project while the editor is open, so automated builds and tests failed. I solved this by running tests and builds on a copy of the project. The character art came as WebP images, which Unity cannot import, so I converted them to PNG.
6. **Scope.** The original Dispatch game is large. I had to keep the scope to five heroes, five connected calls and three endings, and spend the time on a clear architecture instead of more content.

### Question 18: Contributions and AI tool usage

> State each team member's individual contributions. Additionally, state if/how you used
> generative AI tools (ChatGPT, Copilot, etc.) in the project.
>
> _Recommended length: 50-300 words._

**Individual project: Alparslan Çobankara (230504019).** My contributions:

- the game concept and its adaptation of the dispatch idea to Istanbul;
- the story and mission chain;
- the five characters (names, powers, personalities) and the rules for normal, injured and super cards;
- the character sketches and the visual direction (dark comic "KÜL ÇELİK" style, translucent map UI);
- every design decision, including the architecture style;
- testing the builds and giving iterative feedback;
- the final review of code and documentation.

**Use of generative AI.** I used AI tools heavily, as the course FAQ allows, and I validated their output:

- **Claude (Claude Code):** implementation of the core and the Unity UI from my specifications; unit tests; the automated playthrough and the 1,000-campaign checks; the README; the architecture diagrams; and a first draft of this report. It also ran the AI play-test with four simulated player profiles.
- **ChatGPT / Codex:** turning my sketches into card artwork, parts of the UI (menus, animations, localization), the headless verification tools and early report notes.

AI-generated changes were reviewed through compilation, unit tests and gameplay checks as appropriate. Executed checks and limitations are recorded in `VALIDATION.md`; I do not claim that the full suite and a complete playthrough were repeated after every edit. I reviewed the design decisions, trade-offs and patterns and can explain them. These answers reflect my review of the AI-assisted drafts.

### Question 19: Extras

> Did you implement anything not covered by the questions above? What, and why?
>
> _Recommended length: 0-200 words._

- **Two languages.** English is the default and Turkish is available. The switch takes effect instantly from the settings. Turkish is the source text, and the English table is applied at display time, so the core stays language-neutral (ADR 003).
- **Save and continue** with validation and a backup (Questions 11 and 12).
- **AI play-testing.** A console text client, a second adapter on the same `DispatchGame` API, let four AI "players" with different profiles play the full campaign and review it.
- **Story branching.** Story flags make later calls harder after a failure, and there are three endings.
- **Hero depth.** Stress, XP and levels, pair synergy, and normal, injured and super cards with hero-specific bonuses.
- **Release.** A playable Windows build is on [GitHub Releases](https://github.com/Earendil-l/night-shift/releases/tag/v1.0), and a design brief is in the repository `README.md`.

![Personnel file](figures/screen-personnel-file.jpg)
