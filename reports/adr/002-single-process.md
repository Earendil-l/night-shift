# ADR 002: Use a single local application
Status: accepted in implementation.
Context: five missions, five heroes and one local player do not require independently deployed services.
Decision: keep the application in one Unity process with logical assembly boundaries and local content.
Consequences: offline play and simple deployment; no network retry policy required. No shared server state or cross-device campaign persistence is provided. A future multiplayer product would need a new decision.
