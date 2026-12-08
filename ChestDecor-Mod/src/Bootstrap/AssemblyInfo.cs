// AssemblyInfo.cs - assembly attributes of ChestDecor (version, InternalsVisibleTo for the unit test project).

using System.Reflection;
using System.Runtime.CompilerServices;
using ChestDecor.Bootstrap;

// the assembly carries the mod version (Sonar S3904); a test keeps ModVersion = manifest.json
[assembly: AssemblyVersion(Plugin.ModVersion)]

// In quality runs (KydlQuality=true: Sonar coverage, Stryker) the unit tests reference this project instead of linking
// the Domain files, so they need the internal pure rules (MeshIslands, TwoMeansSplit, ...) from here; Stryker mutates
// THIS code.
[assembly: InternalsVisibleTo("ChestDecor.UnitTests")]
