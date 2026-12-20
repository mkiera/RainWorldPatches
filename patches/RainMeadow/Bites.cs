using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class FlowerBites() : OwnerPatch(46, "KarmaFlower", 1)
{
    private Func<object, int> _read = null!;
    protected override void Configure(Type itemType) => _read = Getter<int>(itemType, "bites");
    protected override ulong Capture(object item) => (ulong)_read(item);

    protected override void ApplyState(object item, ulong state)
    {
        if (state is >= 1 and <= 4) Set(item, "bites", (int)state);
    }
}

public sealed class HazerBites() : OwnerPatch(47, "Hazer", 1)
{
    private Func<object, int> _read = null!;
    protected override void Configure(Type itemType) => _read = Getter<int>(itemType, "bites");
    protected override ulong Capture(object item) => (ulong)_read(item);

    protected override void ApplyState(object item, ulong state)
    {
        if (state is >= 1 and <= 3) Set(item, "bites", (int)state);
    }
}
