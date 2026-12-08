// Architecture.cs - marks this build as the KydlDev spec layout (MIGRATION_DECISIONS A1); ArchitectureRulesTests ...

namespace ChestDecor.Core;

/// <summary>
///     Marks this build as the KydlDev spec layout (MIGRATION_DECISIONS A1); ArchitectureRulesTests looks for the tag
///     in the built DLL.
/// </summary>
internal static class Architecture
{
    internal static readonly string Tag = "ChestDecor-KYDL-SPEC-V1";
}
