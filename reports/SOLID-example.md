# SOLID example: dependency inversion

Illustrative tightly coupled code:
```csharp
class Resolver {
    private readonly System.Random random = new System.Random();
    public bool Resolve(int chance) => random.Next(1, 101) <= chance;
}
```
Tests cannot reliably choose the failure branch without controlling randomness.

Implemented approach (abridged):
```csharp
interface IRandomSource { int Roll100(); }
class Resolver {
    private readonly IRandomSource random;
    public Resolver(IRandomSource random) { this.random = random; }
    public bool Resolve(int chance) => random.Roll100() <= chance;
}
```
The real DispatchGame constructor accepts IRandomSource. SystemRandomSource is the production implementation and FixedRandom is supplied by tests. Dependency injection supplies the dependency; depending on the abstraction is the DIP decision. This comparison is explanatory and is not a historical before/after commit claim.
