using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class TamedFriends() : MeadowPatch(75)
{
    private static Type manager = null!;
    private static Func<object, object?> shared = null!, memory = null!, session = null!;
    private static Func<object, IEnumerable> sent = null!;
    private static Func<object, object> body = null!;
    private static Func<object, IList> relations = null!;
    private static Func<object, int> sentNumber = null!, number = null!, seed = null!, tick = null!;
    private static MethodInfo online = null!, find = null!;
    private static WeakReference? lobby;
    private static int read;
    private static List<Avatar> known = [];

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        var social = target.GetType("RainMeadow.SocialMemoryState", true)!;
        var state = target.GetType("RainMeadow.CreatureStateState", true)!;
        var game = Type.GetType("AbstractCreature, Assembly-CSharp", true)!;
        var vanilla = game.Assembly.GetType("SocialMemory", true)!;
        var creature = target.GetType("RainMeadow.OnlineCreature", true)!;
        sent = Getter<IEnumerable>(social, "relationshipStates", "list");
        shared = Getter<object?>(state, "socialMemory");
        body = Getter<object>(creature, "apo");
        session = Getter<object?>(game, "world", "game", "session");
        memory = Getter<object?>(game, "state", "socialMemory");
        relations = Getter<IList>(vanilla, "relationShips");
        var relation = vanilla.GetNestedType("Relationship")!;
        sentNumber = Getter<int>(target.GetType("RainMeadow.SocialMemoryState+RelationshipState", true)!, "subjectID", "number");
        number = Getter<int>(relation, "subjectID", "number");
        seed = Getter<int>(relation, "subjectID", "altSeed");
        tick = Getter<int>(target.GetType("RainMeadow.OnlinePlayer", true)!, "tick");
        find = AccessTools.Method(target.GetType("RainMeadow.OnlineEntity+EntityId", true)!, "FindEntity", [typeof(bool)])
            ?? throw new MissingMethodException("RainMeadow.OnlineEntity+EntityId", "FindEntity");
        online = AccessTools.Method(target.GetType("RainMeadow.Extensions", true)!, "GetOnlineObject", [game.BaseType])
            ?? throw new MissingMethodException("RainMeadow.Extensions", "GetOnlineObject");
        var region = game.Assembly.GetType("RegionState", true)!;

        harmony.Patch(AccessTools.DeclaredConstructor(state, [creature]) ?? throw new MissingMethodException(state.FullName, ".ctor"),
            postfix: Hook(nameof(NamePlayers)));
        harmony.Patch(AccessTools.DeclaredMethod(state, "ReadTo", [game]) ?? throw new MissingMethodException(state.FullName, "ReadTo"),
            postfix: Hook(nameof(FindPlayers)));
        harmony.Patch(AccessTools.DeclaredMethod(region, "AdaptRegionStateToWorld") ?? throw new MissingMethodException(region.FullName, "AdaptRegionStateToWorld"),
            prefix: Hook(nameof(BeforeSave)));
    }

    protected override void Cleanup()
    {
        lobby = null;
        known = [];
    }

    private static HarmonyMethod Hook(string name) => new(typeof(TamedFriends), name);
    private static Func<object, T> Getter<T>(Type type, params string[] path)
    {
        var instance = Expression.Parameter(typeof(object));
        var value = path.Aggregate((Expression)Expression.Convert(instance, type), Expression.PropertyOrField);
        if (value.Type != typeof(T)) value = Expression.Convert(value, typeof(T));
        return Expression.Lambda<Func<object, T>>(value, instance).Compile();
    }

    private readonly struct Avatar(int player, int number, object id)
    {
        public readonly int Player = player, Number = number, Local = (int)Get(id, "number")!;
        public readonly object Id = id;
    }

    // Every game numbers its own slugcats from 0 and gives the other players' slugcats a number of its own.
    private static List<Avatar> Avatars()
    {
        if (Get(manager, "lobby") is not { } current || Get(manager, "mePlayer") is not { } me) return [];
        if (lobby?.Target == current && read == tick(me)) return known;
        var found = new List<Avatar>();
        foreach (var pair in Items(Get(current, "playerAvatars")))
            if (Get(pair, "Value") is { } id && Get(id, "type") is (byte)2 && find.Invoke(id, [true]) is { } entity &&
                Get(Get(entity, "apo"), "ID") is { } local)
                found.Add(new Avatar((ushort)Get(id, "originalOwner")!, (int)Get(id, "id")!, local));
        lobby = new WeakReference(current);
        read = tick(me);
        return known = found;
    }

    // A slugcat travels under its own game's number, which players without this patch already read as themselves.
    // The seed of the ID, which the game never compares, says whose slugcat it is. Meadow saves the seed, so it
    // also holds the cycle: a mark from an earlier one can name someone else.
    private const int Marked = -1000;

    private static int Mark(int player, int cycle) => Marked - (cycle << 16 | player);

    private static int? Player(int mark, int cycle) => mark <= Marked && Marked - mark >> 16 == cycle ? Marked - mark & 0xffff : null;

    private static int Cycle(object creature) =>
        Get(Get(session(creature), "saveState"), "cycleNumber") is int cycle ? Math.Max(cycle, 0) % 30000 : 0;

    // Players' numbers in their own game. After waking, a creature can arrive before its friend's slugcat does.
    private static bool IsSlugcat(int value) => value is >= 0 and < 4;

    private static void NamePlayers(object __instance, object __0)
    {
        var creature = body(__0);
        if (shared(__instance) is not { } state || memory(creature) is not { } mind || relations(mind) is not { Count: > 0 } list) return;
        int cycle = Cycle(creature);
        foreach (var relation in list)
            if (number(relation) < 0 && Player(seed(relation), cycle) is { } friend && Find(friend, ~number(relation)) is >= 0 and var arrived)
                Set(relation, "subjectID", known[arrived].Id);
        foreach (var relation in sent(state))
        {
            int local = sentNumber(relation), index = Avatars().FindIndex(a => a.Local == local);
            if (index < 0 && local >= 0 && !IsSlugcat(local)) continue;
            var id = Get(relation, "subjectID")!;
            Set(id, "number", index >= 0 ? known[index].Number : local < 0 ? ~local : local);
            if (index >= 0) Set(id, "altSeed", Mark(known[index].Player, cycle));
            else if (local >= 0 && Me is { } me) Set(id, "altSeed", Mark(me, cycle));
        }
    }

    private static void FindPlayers(object __instance, object __0)
    {
        if (shared(__instance) == null || memory(__0) is not { } mind || relations(mind) is not { Count: > 0 } list ||
            Owner(__0) is not { } owner) return;
        int cycle = Cycle(__0);
        foreach (var relation in list)
        {
            int value = number(relation);
            var player = Player(seed(relation), cycle);
            var index = Find(player ?? owner, value);
            if (index >= 0) Set(relation, "subjectID", known[index].Id);
            // Someone else's number must not match a slugcat of this game.
            else if (player != null || IsSlugcat(value)) SetId(relation, ~value, Mark(player ?? owner, cycle));
            else if (value >= 0 && known.Exists(a => a.Local == value)) SetId(relation, ~value, -1);
        }
    }

    private static int Find(int player, int value) => Avatars().FindIndex(a => a.Player == player && a.Number == value);

    // The save has no player names. A guest's lizard keeps counting as the host's, or it would no longer sleep in the shelter.
    private static void BeforeSave(object __instance)
    {
        if (Get(Get(manager, "lobby"), "isOwner") is not true) return;
        var avatars = Avatars();
        foreach (var room in Items(Get(Get(__instance, "world"), "abstractRooms")))
            foreach (var creature in Items(Get(room, "creatures")).Concat(Items(Get(room, "entitiesInDens"))))
            {
                if (creature.GetType().Name != "AbstractCreature" || memory(creature) is not { } mind || relations(mind) is not { Count: > 0 } list ||
                    Owner(creature) is not { } owner || owner == Me) continue;
                foreach (var avatar in avatars.Where(a => a.Player == owner))
                {
                    var friend = list.Cast<object>().FirstOrDefault(r => number(r) == avatar.Local);
                    if (friend == null) continue;
                    var other = list.Cast<object>().FirstOrDefault(r => number(r) == avatar.Number);
                    if (other != null && (float)Get(other, "like")! >= (float)Get(friend, "like")!) continue;
                    if (other != null) list.Remove(other);
                    SetId(friend, avatar.Number, -1);
                }
            }
    }

    private static int? Me => Get(Get(manager, "mePlayer"), "inLobbyId") is ushort id ? id : null;
    private static int? Owner(object creature) =>
        online.Invoke(null, [creature]) is { } entity && Get(Get(entity, "owner"), "inLobbyId") is ushort id ? id : null;

    private static void SetId(object relation, int value, int tag)
    {
        var id = Get(relation, "subjectID")!;
        Set(id, "number", value);
        Set(id, "altSeed", tag);
        Set(relation, "subjectID", id);
    }
}
