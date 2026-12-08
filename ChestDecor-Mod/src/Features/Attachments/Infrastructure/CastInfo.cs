// CastInfo.cs - a cast item: what a cooking station "cooks" into something that is not food, and where it is listed

using ChestDecor.Features.Attachments.Domain;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     A cast item: what a cooking station "cooks" into something that is not food (a casting foundry turning a cast
///     into a weapon or armor), and where it is listed.
/// </summary>
internal sealed class CastInfo
{
    internal AttachCategory Category { get; set; }
    internal string Why { get; set; }
}
