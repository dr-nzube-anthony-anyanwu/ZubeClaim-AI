using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Infrastructure.Coverage;

/// <summary>What the database says is left of a benefit, as one row.</summary>
internal sealed record RoomRow(Guid BenefitId, int? UnitsLeft, decimal? AmountLeft, int? FramesLeft, int? LensesLeft, Guid? LargerId, string? Larger, decimal? LargerLeft)
{
    public BenefitRoom ToRoom(string name) => new(BenefitId, name, UnitsLeft, AmountLeft, FramesLeft, LensesLeft,
        LargerId is { } above ? new LargerRoom(above, Larger ?? string.Empty, LargerLeft) : null);
}
