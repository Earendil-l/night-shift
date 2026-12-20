# Architecture

See the C4 diagrams in figures/c4-containers.png and figures/c4-components.png; they are explained in README.md, Question 14.

System context: the player uses a local single-player desktop game. No external service is necessary during play.
Container: one Unity application; JSON content and image assets are packaged locally.

```mermaid
flowchart LR
 P[Player] --> UI[Unity UI and map]
 UI --> F[DispatchGame facade]
 JSON[Local JSON] --> L[ContentLoader]
 L --> HF[HeroFactory / MissionFactory]
 HF --> F
 F --> CMD[Selection commands and history]
 F --> S[Success and random strategies]
 F --> H[Heroes and condition states]
 F --> M[Mission results and flags]
 F -->|phase and team events| UI
 ART[Portrait textures] --> UI
```

Core contains no Unity dependency. UnityAdapter references Core. Editor tooling references UnityEditor and the adapter. Core tests reference Core and NUnit. Resource paths are identifiers in DTOs, not engine types in the domain.
