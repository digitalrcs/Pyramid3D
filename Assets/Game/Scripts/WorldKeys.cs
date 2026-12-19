using System;
using System.Collections.Generic;
using UnityEngine;

// Network indices are short-lived and depend on build order. Only semantic keys are written
// to new saves. Each occurrence counter belongs to one source area, object type and name.
internal static class WorldKeys
{
    public const int Revision = 21701;
    static readonly Dictionary<int, string> objects = new Dictionary<int, string>();
    static readonly Dictionary<int, string> enemies = new Dictionary<int, string>();
    static readonly Dictionary<string, int> reverse = new Dictionary<string, int>();
    static readonly Dictionary<string, int> occurrences = new Dictionary<string, int>();
    static readonly Dictionary<int, string> pickups = new Dictionary<int, string>();
    static readonly Dictionary<string, int> roomItems = new Dictionary<string, int>();
    static string area;
    static int firstItem;
    public static string Area { set => area = value; }

    public static void Begin(int level)
    {
        objects.Clear();
        enemies.Clear();
        reverse.Clear();
        occurrences.Clear();
        pickups.Clear();
        roomItems.Clear();
        firstItem = 0;
        area = "entry";
    }

    static string Key(string category, string name)
    {
        string prefix = category + "/" + area + "/" + name;
        occurrences.TryGetValue(prefix, out int n);
        occurrences[prefix] = n + 1;
        return prefix + "/" + n;
    }

    public static void Object(int id, string name)
    {
        string key = Key("object", name);
        objects.Add(id, key);
        reverse.Add(key, id);
        if (name.StartsWith("Item ", StringComparison.Ordinal))
        {
            string item = name.Substring(5);
            pickups.Add(id, item);
            if (area.StartsWith("items/", StringComparison.Ordinal))
            {
                if (firstItem == 0) firstItem = id;
                int n = 0;
                while (roomItems.ContainsKey(item + "/" + n)) n++;
                roomItems.Add(item + "/" + n, id);
            }
        }
    }

    public static void Enemy(int id, EnemyKind kind)
    {
        string key = Key("enemy", kind.ToString());
        enemies.Add(id, key);
        reverse.Add(key, id);
    }

    internal static string ObjectKey(int id) => objects[id];

    public static List<string> Encode(List<int> ids, bool enemy = false)
    {
        var keys = new List<string>(ids.Count);
        var lookup = enemy ? enemies : objects;
        foreach (int id in ids)
            if (lookup.TryGetValue(id, out string key)) keys.Add(key);
        return keys;
    }

    static bool Resolve(List<string> keys, List<int> result, bool enemy = false)
    {
        if (keys == null) return false;
        result.Clear();
        foreach (string key in keys)
        {
            // A previously collected level-two weapon must not invalidate the whole floor.
            // The replacement has a new key and can be collected on existing runs.
            if (!enemy && key == "object/items/hub/Item spear/0") continue;
            if (string.IsNullOrEmpty(key) || !key.StartsWith(enemy ? "enemy/" : "object/", StringComparison.Ordinal)
                || !reverse.TryGetValue(key, out int id)) return false;
            result.Add(id);
        }
        return true;
    }

    // Immutable pickup manifests from v2.16.0, in source room order. Do not derive these
    // from today's levels. Healing potions were moved between that release and v2.17.
    static readonly string[] originalItems =
    {
        "lamp|bronze khopesh|shield|grain|golden scarab|rope|ivory ibis|healing potion|sun disk|stone weight|bottle|healing potion|magic armor|healing potion|arrows|healing potion",
        "spear|iron weight|lapis tablet|bronze heron|cedar plank|healing potion|crystal vessel|oil flask|healing potion|fire flasks|healing potion|arrows|healing potion",
        "healing potion|star chart|silver crescent|star sapphire|brass cog|bow|arrows|obsidian eye|stone weight|polishing cloth|healing potion|magic armor|healing potion|arrows|healing potion",
        "arrows|healing potion|war axe|reed flute|amber mask|tuning fork|golden reed|fire flasks|echo pearl|wooden mallet|healing potion|fire flasks|healing potion|arrows|healing potion",
        "arrows|healing potion|fire flasks|bronze mirror|jade heart|royal seal|healing potion|serpent crown|stone weight|feather|healing potion|magic armor|healing potion|arrows|healing potion",
        "arrows|fire flasks|healing potion|healing potion|copper rod|feather of maat|ankh of ages|solar heart|stone cube|healing potion|fire flasks|healing potion|arrows|healing potion",
    };

    static void Migrate216(List<int> ids, int level)
    {
        var byNumber = new Dictionary<int, int>();
        var counts = new Dictionary<string, int>();
        int next = firstItem;
        foreach (string item in originalItems[level - 1].Split('|'))
        {
            counts.TryGetValue(item, out int count);
            counts[item] = count + 1;
            if (roomItems.TryGetValue(item + "/" + count, out int current)) byNumber.Add(next, current);
            next++;
        }
        // Earlier objects (secret rooms, walls, etc.) kept their order. Old decorative
        // clutter and removed consumables have no safe counterpart, so leave them intact.
        for (int i = ids.Count - 1; i >= 0; i--)
        {
            int id = ids[i];
            if (id < firstItem) continue;
            if (byNumber.TryGetValue(id, out int mapped)) ids[i] = mapped;
            else ids.RemoveAt(i);
        }
    }

    public static bool Restore(SaveGame.Place p, LevelData level, GameState state)
    {
        if (p.source == 216)
        {
            if (firstItem <= 0) return false;
            Migrate216(p.shared, level.number);
            Migrate216(p.personal, level.number);
            p.broken.RemoveAll(id => id >= firstItem);
        }
        else if (p.source == Revision)
        {
            if (!Resolve(p.sharedKeys, p.shared) || !Resolve(p.personalKeys, p.personal) ||
                !Resolve(p.brokenKeys, p.broken) || !Resolve(p.wallKeys, p.walls) ||
                !Resolve(p.enemyKeys, p.defeated, true)) return false;
        }

        // A tool or relic that was in a departed guest's pack must remain obtainable.
        // Conversely a legacy ID shift must never recreate a second banked or carried relic.
        foreach (var pair in pickups)
        {
            string item = pair.Value;
            if (!QuestItems.Required(level, item)) continue;
            bool gone = state.Has(item) || p.banked.Contains(item) || p.looseItems.Contains(item)
                || QuestItems.Consumed(level, item, p.flags);
            p.personal.Remove(pair.Key);
            p.broken.Remove(pair.Key);
            if (gone && !p.shared.Contains(pair.Key)) p.shared.Add(pair.Key);
            if (!gone) p.shared.RemoveAll(id => id == pair.Key);
        }
        return true;
    }
}
