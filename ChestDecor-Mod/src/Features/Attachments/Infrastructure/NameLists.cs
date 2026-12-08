// NameLists.cs - item prefab name -> a list of names (the traders that sell it, the mobs that drop it).

using System;
using System.Collections.Generic;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Item prefab name (case ignored) -> a list of names, such as the traders that sell the item or the mobs that drop
///     it. A named type so catalog signatures carry no nested generic arguments.
/// </summary>
internal sealed class NameLists : Dictionary<string, List<string>>
{
    /// <summary>An empty map whose keys ignore case.</summary>
    internal NameLists() : base(StringComparer.OrdinalIgnoreCase)
    {
        ModLog.Verbose($"NameLists: created, comparer {Comparer.GetType().Name}");
    }
}
