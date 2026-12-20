# ADR 001: Keep game rules independent of Unity
Status: accepted in implementation.
Context: mission resolution, injuries and character progression must be repeatable in tests and should survive UI redesigns.
Decision: place domain rules in Nobet.Core with noEngineReferences enabled. Let the Unity adapter supply input, JSON loading, graphics and randomness through explicit interfaces.
Consequences: rules can be compiled and tested outside Unity. Additional DTOs and interfaces must be maintained. Scene and animation behavior still require separate runtime checks.
