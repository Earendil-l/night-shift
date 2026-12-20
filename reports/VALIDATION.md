# Validation record

## Executed checks
- 23/23 existing NUnit test methods passed using the Unity-bundled Mono compiler/runtime and the project's NUnit assembly. This was an independent runner, not Unity Test Runner.
- 1,000/1,000 actual-content campaigns completed exactly five calls without progression blockage. Seeds: 0-999. Policy: choose available heroes ranked by requirement coverage, take the best previewed disruption option, spend points on the lowest stat, use overtime/forfeit fail-safes when needed.
- Endings under this policy: Good 855, Mixed 18, Bad 127. This sample is not a human playtest or an exhaustive balance proof. No arbitrary balance changes were made on this evidence alone.
- Core and UnityAdapter sources compiled against installed Unity engine and uGUI references using Roslyn and .NET Standard 2.1 reference assemblies. Successful compilation does not validate scene appearance.

## Pending acceptance checks
- Unity Editor startup did not produce a test result in this environment. No fresh Unity Windows build was produced during this pass.
- Check at 1920x1080 and 2560x1440: mission panel, radar, navigation, dossier transition, card hover, sea grid alignment.
- Confirm all three portrait states and screen return paths manually.
- Produce a fresh Windows build after final art integration; test that build independently.
- The existing Builds/Windows/NightShift.exe must not be assumed to include these source changes.
- Three character portrait sets remain placeholders.

## Reproduction
See tools/verification/Run-CoreChecks.ps1 for independent core tests and campaign checks.
Unity: Window > General > Test Runner > EditMode > Run All.
Build: Night Shift > Windows için derle.
