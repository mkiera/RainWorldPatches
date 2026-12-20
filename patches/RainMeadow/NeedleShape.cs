using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class NeedleShape() : OwnerPatch(50, "Spear", 1)
{
    private Func<object, bool> _isNeedle = null!;
    private Func<object, int> _shape = null!;

    protected override void Configure(Type itemType)
    {
        _isNeedle = Getter<bool>(itemType, "spearmasterNeedle");
        _shape = Getter<int>(itemType, "spearmasterNeedleType");
    }

    protected override bool Matches(object item) => _isNeedle(item);

    protected override ulong Capture(object item) => (ulong)_shape(item);

    protected override void ApplyState(object item, ulong state)
    {
        if (state <= 2 && _shape(item) != (int)state)
            Set(item, "spearmasterNeedleType", (int)state);
    }
}
