using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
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
    private static Func<object, List<string>> extras = null!;
    private static Func<object, float> like = null!;
    private static Func<object, int> sentNumber = null!, number = null!, seed = null!, tick = null!;
    private static MethodInfo online = null!, find = null!;
    private static WeakReference? lobby;
    private static int read;
    private static List<Avatar> known = [];
    private static ConditionalWeakTable<object, Dictionary<int, string>> met = new();
    private static ConditionalWeakTable<object, string> names = new();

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
        extras = Getter<List<string>>(relation, "unrecognizedSaveStrings");
        like = Getter<float>(relation, "like");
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
            prefix: Hook(nameof(BeforeRead)), postfix: Hook(nameof(FindPlayers)));
        harmony.Patch(AccessTools.DeclaredMethod(region, "AdaptRegionStateToWorld") ?? throw new MissingMethodException(region.FullName, "AdaptRegionStateToWorld"),
            prefix: Hook(nameof(BeforeSave)), finalizer: Hook(nameof(AfterSave)));
    }

    protected override void Cleanup()
    {
        lobby = null;
        known = [];
        met = new();
        names = new();
    }

    private static HarmonyMethod Hook(string name) => new(typeof(TamedFriends), name);
    private static Func<object, T> Getter<T>(Type type, params string[] path)
    {
        var instance = Expression.Parameter(typeof(object));
        var value = path.Aggregate((Expression)Expression.Convert(instance, type), Expression.PropertyOrField);
        if (value.Type != typeof(T)) value = Expression.Convert(value, typeof(T));
        return Expression.Lambda<Func<object, T>>(value, instance).Compile();
    }

    private readonly struct Avatar(int player, int number, object id, string name)
    {
        public readonly string Name = name;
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
                Get(entity, "apo") is { } slugcat && Get(slugcat, "ID") is { } local)
            {
                var avatar = new Avatar((ushort)Get(id, "originalOwner")!, (int)Get(id, "id")!, local, Name(Get(Get(pair, "Key"), "id")));
                found.Add(avatar);
                if (avatar.Player != Me && session(slugcat) is { } game) met.GetOrCreateValue(game)[avatar.Local] = avatar.Name;
            }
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
            if (Friend(relation) is { } name && Home(name) is { } home)
            {
                if (number(relation) != home.Local) Set(relation, "subjectID", home.Id);
            }
            else if (number(relation) < 0 && Player(seed(relation), cycle) is { } friend && Find(friend, ~number(relation)) is >= 0 and var arrived)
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

    private static void BeforeRead(object __0, out IList? __state) => __state = memory(__0) is { } mind ? relations(mind) : null;

    private static void FindPlayers(object __instance, object __0, IList? __state)
    {
        if (shared(__instance) == null || memory(__0) is not { } mind || relations(mind) is not { Count: > 0 } list) return;
        if (Owner(__0) is { } owner) Localize(list, owner, Cycle(__0));
        if (__state != null && !ReferenceEquals(__state, list)) KeepNames(__state, list);
    }

    private static void Localize(IList list, int owner, int cycle)
    {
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

    // The save only knows the host's slugcat, and the game takes a lizard along only when it likes that one. So a guest's
    // friend is saved as the host's, with the guest's name in a field that the game keeps but does not read.
    private const string Tag = "RWCFRIEND<rB>";

    private static string? Friend(object relation) =>
        extras(relation) is { Count: > 0 } saved ? saved.Find(e => e.StartsWith(Tag, StringComparison.Ordinal))?.Substring(Tag.Length) : null;

    // A LAN player has no account. The port changes with each start of the game.
    private static string Name(object? id)
    {
        if (id == null) return "";
        if (names.TryGetValue(id, out var name)) return name;
        string account = Convert.ToString(Get(id, "steamID") ?? Get(Get(id, "endPoint"), "Address") ?? Get(id, "name")) ?? "";
        using var sha = SHA256.Create();
        name = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(account)), 0, 8).Replace("-", "");
        names.Add(id, name);
        return name;
    }

    // The host's own friends are saved without a name.
    private static Avatar? Home(string name)
    {
        var host = Get(Get(Get(manager, "lobby"), "owner"), "inLobbyId") as ushort?;
        int index = Avatars().FindIndex(a => a.Name == name && a.Player != host);
        return index >= 0 ? known[index] : null;
    }

    private static bool Hosting => Get(Get(manager, "lobby"), "isOwner") is true;

    // Meadow replaces the whole memory with each update from another player.
    private static void KeepNames(IList before, IList now)
    {
        for (int i = 0; i < before.Count; i++)
        {
            if (Friend(before[i]!) is not { } name) continue;
            int value = number(before[i]!), nth = 0;
            for (int j = 0; j < i; j++)
                if (number(before[j]!) == value) nth++;
            var relation = Home(name) is { } home ? now.Cast<object>().FirstOrDefault(r => number(r) == home.Local) : null;
            relation ??= now.Cast<object>().Where(r => number(r) == value).ElementAtOrDefault(nth);
            if (relation != null && Friend(relation) == null) extras(relation).Add(Tag + name);
        }
    }

    private sealed class Saved(object mind, IList list, List<(object Relation, object Id, string? Added)> changed)
    {
        public void Undo()
        {
            foreach (var (relation, id, added) in changed)
            {
                Set(relation, "subjectID", id);
                if (added != null) extras(relation).Remove(added);
            }
            Set(mind, "relationShips", list);
        }
    }

    private static void BeforeSave(object __instance, out List<Saved>? __state)
    {
        __state = null;
        if (!Hosting) return;
        Avatars();
        var saved = __state = [];
        foreach (var room in Items(Get(Get(__instance, "world"), "abstractRooms")))
            foreach (var creature in Items(Get(room, "creatures")).Concat(Items(Get(room, "entitiesInDens"))))
                if (creature.GetType().Name == "AbstractCreature" && memory(creature) is { } mind && relations(mind) is { Count: > 0 } list)
                    SaveAsHosts(session(creature), mind, list, saved);
    }

    private static void SaveAsHosts(object? game, object mind, IList list, List<Saved> saved)
    {
        Dictionary<int, string>? guests = null;
        if (game != null) met.TryGetValue(game, out guests);
        var changed = new List<(object, object, string?)>();
        foreach (var relation in list)
        {
            string? name = null, before = Friend(relation);
            if (guests?.TryGetValue(number(relation), out name) is not true) name = before;
            if (name == null) continue;
            var id = Get(relation, "subjectID")!;
            string? added = before == null ? Tag + name : null;
            if (added != null) extras(relation).Add(added);
            SetId(relation, 0, -1);
            changed.Add((relation, id, added));
        }
        if (changed.Count == 0) return;
        saved.Add(new Saved(mind, list, changed));
        // The game reads the first entry of a number, so the best friend goes first.
        var sorted = (IList)Activator.CreateInstance(list.GetType())!;
        foreach (var relation in list.Cast<object>().OrderByDescending(like)) sorted.Add(relation);
        Set(mind, "relationShips", sorted);
    }

    private static void AfterSave(List<Saved>? __state) => __state?.ForEach(s => s.Undo());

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
