# Project report: Software Design and Architecture

Status: implementation-based report draft. Student number and final screenshots must be supplied before submission. Visual acceptance and a fresh Windows build remain pending. No unperformed tests are claimed.

## Group information
### Question 1: Group members
Individual project. GitHub: Earendil-l. Student name and student ID: to be completed by the student.

### Question 2: Third-party frameworks
Unity 6000.5.0f1 hosts the game. Unity uGUI renders the interface; NUnit assertions support the core tests. Content is loaded with Unity JsonUtility. No external network service is required. The optional local Segoe UI font is not distributed through GitHub; a built-in font is used when it is absent.

## Structure and design principles (Modules 1-2)
### Question 3: Package structure
The Core assembly contains stats, heroes, missions, content factories and dispatching rules. Its assembly definition disallows Unity references. UnityAdapter handles resources, UI, map rendering and animation. Editor contains build commands, Tests contains core tests, and Resources contains JSON content and portraits. Keeping domain rules independent of rendering allows the same rules to be exercised without starting Unity.

### Question 4: SOLID in practice
DIP example: a tightly coupled implementation could construct System.Random directly inside mission resolution. Night Shift instead depends on IRandomSource, supplied through the DispatchGame constructor. Production uses SystemRandomSource; tests use FixedRandom to force outcomes. Before: outcome tests would depend on unpredictable random values. After: tests specify rolls and verify injury, failure and rewind behavior deterministically. This is an architectural comparison of coupling, not a claim that a historical pre-refactor commit is available. See SOLID-example.md for code.

## Design patterns (Modules 3-4)
### Question 5: Creational or structural patterns
Factory Method: ContentFactory fixes validation and creation, while HeroFactory and MissionFactory provide the concrete build steps. Builder: MissionBuilder assembles optional coordinates, disruptions, flags and difficulty adjustments before validating a mission. Facade: DispatchGame coordinates content, selection commands, success calculation, hero conditions and outcomes behind the UI-facing API. Patterns are used to isolate changing content and rules, rather than adding parallel frameworks for each task.

### Question 6: Behavioral patterns
Strategy: success calculation, team stat aggregation, randomness and hero traits have replaceable interfaces. State: available, deployed, resting and injured conditions own availability and progression behavior. Command: assignments, removals and coffee actions are recorded and undoable during planning. Observer: phase and team events cause the Unity UI to redraw without introducing engine references into the core. CardState is a visual enum; it is not itself a polymorphic State-pattern implementation.

## Architectural style (Module 5)
### Question 7: Architectural style
Ports and Adapters separates the engine-independent game core from Unity input, rendering and resource loading. Modifiability and testability drove this decision. It adds interface and DTO maintenance and some mapping work. A single-process local application is appropriate for the small single-player scope; a service deployment would introduce unnecessary operational complexity.

## Domain-driven design (Module 6)
### Question 8: Domain model
Hero, StatBlock, Mission, TeamSelection, MissionResult and SynergyTracker express the dispatch domain. A roster of heroes is assigned to a mission with limited slots; a result changes hero states, story flags and subsequent mission difficulty. Content authoring and runtime dispatch are separate concerns. The implementation does not claim multiple independently deployed bounded contexts or a full DDD framework.

## Microservices (Module 7)
### Question 9: Service decomposition
The game is one local Unity application. Splitting it into microservices would add network failure modes and deployment overhead without improving the five-call single-player experience. Logical boundaries are enforced through assemblies and interfaces.

### Question 10: API design
There is no HTTP endpoint. The in-process contract is DispatchGame: Start, ToggleHero, CanAssign, Undo, Dispatch, PreviewDisruption, ResolveDisruption and Continue. Dispatch requires planning phase and a nonempty team; it moves the game to disruption or debrief. UI code checks guards before issuing commands. PhaseChanged and TeamChanged are notifications consumed by the adapter.

## Distributed systems and resilience (Module 8)
### Question 11: Resilience patterns
There is no inter-service request, so retries and circuit breakers are not artificially added. Local recovery paths include overtime when all eligible heroes are resting and forfeiting a call when everyone is injured. Missing portraits show a placeholder and missing optional font uses a built-in fallback. These are local robustness measures, not distributed resilience patterns.

### Question 12: Consistency trade-offs
Not applicable to a distributed datastore: all session state is held in one local process. The game currently does not promise persistent campaign saves.

## Architecture documentation (Module 9)
### Question 13: Architecture Decision Records
See adr/001-engine-independent-core.md and adr/002-single-process.md. They record context, decision and consequences for actual architectural choices.

### Question 14: Architecture diagram
See ARCHITECTURE.md. A user operates the Unity UI, which calls DispatchGame. The facade coordinates selection commands, strategies, hero conditions and mission results. Resource loading maps JSON definitions into domain objects. Portraits and the map belong to the adapter; the core has no reference to Unity. The diagram is a component-oriented view within a C4-style system/container description, not a claim of multiple deployed containers.

## Quality evaluation and refactoring (Module 10)
### Question 15: Quality attribute scenario
Testability scenario: after changing a hero trait or mission requirement, a developer should be able to repeat mission-outcome checks without launching the renderer or depending on unpredictable random rolls. All 23 existing NUnit test methods passed using Mono and NUnit assertions in an independent runner. In addition, 1,000 real-content campaigns with seeds 0-999 completed all five calls without a progression blockage under a greedy assignment policy. These checks validate core rules, not UI appearance. Details and limitations: VALIDATION.md.

### Question 16: Refactor driven by the evaluation
The review identified that dossier animation continued to force a stored portrait position after its animation completed. The presentation component was changed to stop changing transforms after the transition, allowing layout recalculation to own the final positions. Runtime visual acceptance is still pending; this report does not treat the source edit as proof of a correct visual result.

## Overall discussion
### Question 17: Struggles
The main difficulties were aligning the map with its sea continuation without changing geographic scale, preserving readable portrait artwork while feathering its edges, and coordinating dynamically generated UI with animated layouts. Keeping rules outside Unity made it possible to validate game behavior despite editor startup limitations. Character artwork remains incomplete for three roster members, so this is not yet an art-complete submission.

### Question 18: Contributions and AI tool usage
This is an individual student project. The student supplied the concept, character stories, sketches, visual direction and iterative acceptance feedback. Claude assisted with initial implementation, code review and repository documentation. Codex assisted with character artwork generation from sketches, UI implementation, core checks and report preparation. Generated code and artwork were edited through feedback. The student must review and understand the submitted implementation and confirm the final description of personal contributions.

### Question 19: Extras
Original Istanbul map and linked crisis story, three visual card states, hero synergy, stress, overtime recovery, and class-specific super bonuses. No code or artwork from Dispatch is included. It is a design reference for the dispatch management loop.
