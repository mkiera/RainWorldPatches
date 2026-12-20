using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class GrubBeam() : OwnerPatch(48, "VultureGrub", 2)
{
    private sealed class Display
    {
        public bool Signalling;
        public int Mode;
        public uint Updated;
    }

    private static GrubBeam? _current;
    private ConditionalWeakTable<object, Display> _displays = new();
    private Func<object, object?> _graphics = null!;
    private Func<object, bool> _signalling = null!;
    private Func<object, int> _mode = null!, _counter = null!;

    protected override void AdditionalHooks(Harmony harmony, Type itemType)
    {
        _graphics = Getter<object?>(itemType, "graphicsModule");
        _signalling = Getter<bool>(itemType, "Singalling");
        _mode = Getter<int>(itemType, "callingMode");
        _counter = Getter<int>(itemType, "singalCounter");
        var graphics = itemType.Assembly.GetType("VultureGrubGraphics", true)!;
        harmony.Patch(AccessTools.DeclaredMethod(graphics, "Update"),
            transpiler: new HarmonyMethod(typeof(GrubBeam), nameof(ShowRemoteSignal)));
        _current = this;
    }

    protected override void Reset()
    {
        base.Reset();
        _displays = new();
    }

    protected override ulong Capture(object item)
    {
        if (_graphics(item) is { } graphics) _displays.Remove(graphics);
        var remaining = _signalling(item) ? (byte)_counter(item) : (byte)0;
        return remaining | (ulong)(_mode(item) + 1) << 8;
    }

    protected override void ApplyState(object item, ulong state)
    {
        int mode = (int)(state >> 8) - 1;
        if (mode > 1 || (byte)state > 200 || _graphics(item) is not { } graphics) return;
        var display = _displays.GetOrCreateValue(graphics);
        bool signalling = (byte)state > 0;
        if (mode != 0 && mode != display.Mode && (signalling || display.Signalling))
            Set(graphics, "blinking", 220);
        display.Signalling = signalling;
        display.Mode = mode;
        display.Updated = Clock;
    }

    private static Display? Remote(object graphics) =>
        _current is { Ready: true } patch && patch._displays.TryGetValue(graphics, out var display) &&
        unchecked(patch.Clock - display.Updated) < 25 ? display : null;

    private static bool Beam(bool local, object graphics) => Remote(graphics)?.Signalling ?? local;
    private static int Colour(int local, object graphics) => Remote(graphics)?.Mode ?? local;

    private static IEnumerable<CodeInstruction> ShowRemoteSignal(IEnumerable<CodeInstruction> instructions)
    {
        // Changing the grub's signal timer would also make the observer's AI search for a vulture.
        int beams = 0, colours = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            string method;
            if (instruction.operand is MethodInfo { Name: "get_Singalling", DeclaringType.Name: "VultureGrub" })
            {
                method = nameof(Beam);
                beams++;
            }
            else if (instruction.opcode == OpCodes.Ldfld &&
                instruction.operand is FieldInfo { Name: "callingMode", DeclaringType.Name: "VultureGrub" })
            {
                method = nameof(Colour);
                colours++;
            }
            else continue;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(GrubBeam), method));
        }
        if (beams != 1 || colours == 0) throw new InvalidOperationException("The vulture grub display has changed.");
    }
}
