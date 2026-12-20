using System.Runtime.CompilerServices;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class CellActivity() : OwnerPatch(49, "MoreSlugcats.EnergyCell", 4)
{
    private ConditionalWeakTable<object, object> _initialized = new();
    private Func<object, float> _usingTime = null!, _recharging = null!;

    protected override void Configure(Type itemType)
    {
        _usingTime = Getter<float>(itemType, "usingTime");
        _recharging = Getter<float>(itemType, "recharging");
    }

    protected override void Reset()
    {
        base.Reset();
        _initialized = new();
    }

    protected override bool Changed(ulong previous, ulong current) =>
        ((ushort)previous == 0) != ((ushort)current == 0) || (previous >> 16 == 0) != (current >> 16 == 0);

    protected override ulong Capture(object item)
    {
        _initialized.GetOrCreateValue(item);
        return (ushort)_usingTime(item) | (ulong)(ushort)_recharging(item) << 16;
    }

    protected override void ApplyState(object item, ulong state)
    {
        int active = (ushort)state, recharging = (ushort)(state >> 16);
        if (active > 600 || recharging > 400 || _initialized.TryGetValue(item, out _)) return;
        // Only seed a fresh copy. Pickup input and nearby cells drive subsequent activations locally.
        _initialized.Add(item, new object());
        if (_usingTime(item) > 0 || _recharging(item) > 0) return;
        Set(item, "usingTime", (float)active);
        Set(item, "recharging", (float)recharging);
    }
}
