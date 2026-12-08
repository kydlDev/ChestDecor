// LockAttempt.cs - the answer of one try to take a chest's editor lock: the result and who holds it

using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Features.Decoration.Infrastructure;

/// <summary>
///     The answer of one try to take a chest's editor lock: the result and, when another player holds it, that player's
///     name (null otherwise).
/// </summary>
public sealed class LockAttempt
{
    public LockAttempt(ChestDecorator.LockResult result, string holder)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("LockAttempt.LockAttempt", RuleLog.StatusSeconds,
                $"LockAttempt.LockAttempt(result={result}, holder={holder})");
        }

        Result = result;
        Holder = holder;
    }

    public ChestDecorator.LockResult Result { get; }
    public string Holder { get; }
}
