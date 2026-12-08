// AssemblyInfo.cs - assembly attributes of ChestDecor (InternalsVisibleTo for the unit test project).

using System.Runtime.CompilerServices;

// In quality runs (KydlQuality=true: Sonar coverage, Stryker) the unit tests reference this project instead of linking
// the Domain files, so they need the internal pure rules (MeshIslands, TwoMeansSplit, ...) from here; Stryker mutates
// THIS code.
[assembly: InternalsVisibleTo("ChestDecor.UnitTests")]
