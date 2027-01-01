using System.Text.Json;
using System.Text.Json.Nodes;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>可见状态的平铺：双方英雄、法力、手牌、战场、牌库和奥秘的张数、武器、技能，一行一个键。反事实只准差声明的那一项，差在哪就从这份平铺上读。</summary>
public static class BankState
{
    /// <summary>键按字典序排好的平铺；手牌按「卡牌 ID + 同名第几份」认，去掉一份不挪动别的行。</summary>
    public static SortedDictionary<string, string> Snapshot(Game game)
    {
        var lines = new SortedDictionary<string, string>(StringComparer.Ordinal);
        lines["turn"] = game.Turn.ToString();
        lines["current"] = game.CurrentPlayer.PlayerId.ToString();
        foreach (int seat in new[] { 1, 2 })
        {
            Controller player = Player(game, seat);
            string p = $"p{seat}";
            lines[$"hero.{p}.health"] = player.Hero.Health.ToString();
            lines[$"hero.{p}.armor"] = player.Hero.Armor.ToString();
            lines[$"hero.{p}.attack"] = player.Hero.AttackDamage.ToString();
            lines[$"mana.{p}"] = player.BaseMana.ToString();
            lines[$"mana.{p}.used"] = player.UsedMana.ToString();
            lines[$"mana.{p}.temp"] = player.TemporaryMana.ToString();
            lines[$"mana.{p}.locked"] = player.OverloadLocked.ToString();
            lines[$"deck.{p}"] = player.DeckZone.Count.ToString();
            lines[$"secrets.{p}"] = player.SecretZone.Count.ToString();
            lines[$"power.{p}.exhausted"] = player.Hero.HeroPower?.IsExhausted == true ? "1" : "0";
            lines[$"weapon.{p}"] = player.Hero.Weapon == null ? "-" : $"{player.Hero.Weapon.Card.Id}@{player.Hero.Weapon.Durability}";
            var copies = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var card in player.HandZone)
            {
                string id = card.Card.Id;
                int k = copies.TryGetValue(id, out int seen) ? seen : 0;
                copies[id] = k + 1;
                lines[$"hand.{p}#{id}#{k}"] = card.Cost.ToString();
            }
            for (int i = 0; i < player.BoardZone.Count; i++)
            {
                var minion = player.BoardZone[i];
                string flags = (minion.HasTaunt ? "t" : "") + (minion.HasDivineShield ? "s" : "") + (minion.IsFrozen ? "f" : "")
                    + (minion.IsExhausted ? "e" : "") + (minion.NumAttacksThisTurn > 0 ? "a" : "");
                lines[$"board.{p}[{i}]"] = $"{minion.Card.Id} {minion.AttackDamage}/{minion.Health}{flags}";
            }
        }
        return lines;
    }

    /// <summary>两份平铺之间值变了或有无变了的键。</summary>
    public static List<string> Diff(SortedDictionary<string, string> before, SortedDictionary<string, string> after)
    {
        var keys = new SortedSet<string>(before.Keys, StringComparer.Ordinal);
        keys.UnionWith(after.Keys);
        return keys.Where(key => !before.TryGetValue(key, out var a) || !after.TryGetValue(key, out var b) || a != b).ToList();
    }

    /// <summary>座位号就是 Controller.PlayerId（1、2）；别拿 Controller.Id（实体号）当座位。</summary>
    public static Controller Player(Game game, int seat) => seat == 1 ? game.Player1 : game.Player2;
}

/// <summary>
/// 反事实改动（题库的 changes）：决策前在局面副本上改一步。能改的只有几样看得见的数：战场随从的嘲讽、生命、攻击，
/// 英雄的生命、护甲，永久水晶和已用魔法，手牌某一份的费用，去掉或加进一张手牌。from 先和现值核对，改完再核平铺只差那一个键。
/// </summary>
public static class BankChanges
{
    private sealed class Target
    {
        internal string Area, Property;        // board / hero / mana / hand；属性名
        internal int Seat, Index, Copy;
        internal string Card;
    }

    /// <summary>改一步：from 对不上、下标越界、牌不在手里都返回原因；成功返回 null。</summary>
    public static string Apply(Game game, BankChange change)
    {
        Target t = Parse(change.Field, out string error);
        if (t == null) return error;
        Controller player = BankState.Player(game, t.Seat);
        switch (t.Area)
        {
            case "board":
            {
                if (t.Index < 0 || t.Index >= player.BoardZone.Count) return $"{change.Field}: p{t.Seat} has no minion at index {t.Index} ({player.BoardZone.Count} on the board)";
                var minion = player.BoardZone[t.Index];
                switch (t.Property)
                {
                    case "taunt":
                    {
                        if (!IsBool(change.From, out bool taunt) || minion.HasTaunt != taunt) return Mismatch(change, minion.HasTaunt ? "true" : "false");
                        if (!IsBool(change.To, out bool setTaunt)) return $"{change.Field}: 'to' must be true or false";
                        minion.HasTaunt = setTaunt;
                        return null;
                    }
                    case "health":
                    {
                        if (!IsInt(change.From, out int health) || minion.Health != health) return Mismatch(change, minion.Health);
                        if (!IsInt(change.To, out int setHealth) || setHealth < 1) return $"{change.Field}: 'to' must be a positive integer";
                        minion.Health = setHealth;
                        return null;
                    }
                    case "attack":
                    {
                        if (!IsInt(change.From, out int attack) || minion.AttackDamage != attack) return Mismatch(change, minion.AttackDamage);
                        if (!IsInt(change.To, out int setAttack) || setAttack < 0) return $"{change.Field}: 'to' must be a non-negative integer";
                        minion.AttackDamage = setAttack;
                        return null;
                    }
                    default:
                        return $"{change.Field}: a board minion has taunt, health and attack, not '{t.Property}'";
                }
            }
            case "hero":
            {
                switch (t.Property)
                {
                    case "health":
                    {
                        if (!IsInt(change.From, out int health) || player.Hero.Health != health) return Mismatch(change, player.Hero.Health);
                        if (!IsInt(change.To, out int setHealth) || setHealth < 1) return $"{change.Field}: 'to' must be a positive integer";
                        player.Hero.Health = setHealth;
                        return null;
                    }
                    case "armor":
                    {
                        if (!IsInt(change.From, out int armor) || player.Hero.Armor != armor) return Mismatch(change, player.Hero.Armor);
                        if (!IsInt(change.To, out int setArmor) || setArmor < 0) return $"{change.Field}: 'to' must be a non-negative integer";
                        player.Hero.Armor = setArmor;
                        return null;
                    }
                    default:
                        return $"{change.Field}: a hero has health and armor, not '{t.Property}'";
                }
            }
            case "mana":
            {
                if (!IsInt(change.From, out int from) || !IsInt(change.To, out int to) || to < 0) return $"{change.Field}: from/to must be non-negative integers";
                if (t.Property == null)
                {
                    if (player.BaseMana != from) return Mismatch(change, player.BaseMana);
                    player.BaseMana = to;
                    return null;
                }
                if (t.Property == "used")
                {
                    if (player.UsedMana != from) return Mismatch(change, player.UsedMana);
                    player.UsedMana = to;
                    return null;
                }
                return $"{change.Field}: mana has no '{t.Property}'";
            }
            case "hand":
            {
                var copies = player.HandZone.Where(card => card.Card.Id == t.Card).ToList();
                bool present = copies.Count > t.Copy;
                if (t.Property == null)
                {
                    // 去一张（1 -> 0）或加一张（0 -> 1）：去了的放旁区，不进墓地，不触发任何「弃掉」的效果。
                    if (!IsInt(change.From, out int f) || !IsInt(change.To, out int g) || (f is not (0 or 1)) || (g is not (0 or 1)) || f == g)
                        return $"{change.Field}: removing or adding a hand card is 1 -> 0 or 0 -> 1";
                    if (present != (f == 1)) return Mismatch(change, present ? 1 : 0);
                    if (g == 0)
                    {
                        IPlayable card = copies[t.Copy];
                        Generic.RemoveFromZone(player, card);
                        player.SetasideZone.Add(card);
                        return null;
                    }
                    Card definition = Cards.FromId(t.Card);
                    if (definition == null) return $"{change.Field}: the engine does not have card {t.Card}";
                    Generic.AddHandPhase(player, Entity.FromCard(player, definition));
                    return null;
                }
                if (t.Property == "cost")
                {
                    if (!present) return $"{change.Field}: p{t.Seat} has no copy {t.Copy} of {t.Card} in hand";
                    IPlayable copy = copies[t.Copy];
                    if (!IsInt(change.From, out int cost) || copy.Cost != cost) return Mismatch(change, copy.Cost);
                    if (!IsInt(change.To, out int setCost) || setCost < 0) return $"{change.Field}: 'to' must be a non-negative integer";
                    copy.Cost = setCost;
                    return null;
                }
                return $"{change.Field}: a hand card has cost, or 1 -> 0 to remove it, not '{t.Property}'";
            }
            default:
                return $"{change.Field}: unknown area '{t.Area}'";
        }
    }

    /// <summary>这条改动在平铺上应该只动的那一个键（费用的 .cost 落到手牌那行，去掉一张是那行有无）。</summary>
    public static string SnapshotKey(BankChange change)
    {
        // 英雄生命单独占一行，不能像随从那样把 .health 并入实体键。
        if (change.Field.StartsWith("hero.", StringComparison.Ordinal)) return change.Field;
        // 平铺快照的键到槽位为止（hand.p1#卡#0、board.p2[0]）；field 上的属性后缀截掉才能对上。
        foreach (string suffix in new[] { ".cost", ".taunt", ".health", ".attack" })
            if (change.Field.EndsWith(suffix, StringComparison.Ordinal)) return change.Field[..^suffix.Length];
        return change.Field;
    }

    private static string Mismatch(BankChange change, int current) => Mismatch(change, current.ToString());

    private static string Mismatch(BankChange change, string current) =>
        $"the change does not apply: {change.Field} is {current} in the position, the change says from {change.From?.ToJsonString() ?? "null"}";

    private static bool IsInt(JsonNode node, out int value)
    {
        value = 0;
        if (node is not JsonValue v || v.GetValueKind() != JsonValueKind.Number) return false;
        decimal number = v.GetValue<decimal>();
        if (number != Math.Truncate(number)) return false;
        value = v.GetValue<int>();
        return true;
    }

    private static bool IsBool(JsonNode node, out bool value)
    {
        value = false;
        if (node is not JsonValue v) return false;
        if (v.GetValueKind() == JsonValueKind.True) { value = true; return true; }
        if (v.GetValueKind() == JsonValueKind.False) return true;
        return false;
    }

    // board.p2[0].taunt · hero.p1.health · mana.p1 / mana.p1.used · hand.p1#CS2_029#0 / hand.p1#CS2_029#0.cost
    private static Target Parse(string field, out string error)
    {
        error = null;
        var match = System.Text.RegularExpressions.Regex.Match(field ?? "",
            @"^(board|hero|mana|hand)\.p([12])(?:\[(\d+)\]|#([A-Za-z0-9_]+)#(\d+))?(?:\.([a-z]+))?$");
        if (!match.Success) { error = $"{field}: not a counterfactual field (board.p2[0].taunt, hero.p1.health, mana.p1, hand.p1#<card>#0[.cost])"; return null; }
        var t = new Target { Area = match.Groups[1].Value, Seat = int.Parse(match.Groups[2].Value), Property = match.Groups[6].Success ? match.Groups[6].Value : null };
        switch (t.Area)
        {
            case "board" when !match.Groups[3].Success: error = $"{field}: a board field names a minion index"; return null;
            case "hand" when !match.Groups[4].Success: error = $"{field}: a hand field names a card and its copy"; return null;
            case "hero" or "mana" when match.Groups[3].Success || match.Groups[4].Success: error = $"{field}: not a hero or mana field"; return null;
            case "hero" when t.Property == null: error = $"{field}: a hero field names health or armor"; return null;
        }
        if (match.Groups[3].Success) t.Index = int.Parse(match.Groups[3].Value);
        if (match.Groups[4].Success) { t.Card = match.Groups[4].Value; t.Copy = int.Parse(match.Groups[5].Value); }
        if (t.Area == "board" && t.Property == null) { error = $"{field}: a board field names taunt, health or attack"; return null; }
        return t;
    }
}

/// <summary>决定点上的合法清单：普通决定就是 Runner.Legal；换牌只要行动方自己的留牌选项（Runner.Legal 在两家都换牌时先列二号位）。</summary>
public static class BankLegal
{
    /// <summary>行动方 seat 在这一局上的合法决定；换牌按引擎的换牌选项列全。</summary>
    public static List<PlayerTask> Of(Game game, int seat)
    {
        Controller actor = BankState.Player(game, seat);
        if (actor.Choice?.ChoiceType == ChoiceType.MULLIGAN) return Mulligan(actor);
        return Runner.Legal(game);
    }

    /// <summary>一个玩家的全部留牌选项（引擎的换牌选项是留下的清单），顺序和 Runner.Legal 一致。</summary>
    public static List<PlayerTask> Mulligan(Controller actor)
    {
        int[] cards = actor.Choice.Choices.OrderBy(id => id).ToArray();
        return Enumerable.Range(0, 1 << cards.Length)
            .Select(mask => (PlayerTask)ChooseTask.Mulligan(actor, cards.Where((_, bit) => (mask & (1 << bit)) != 0).ToList()))
            .ToList();
    }

    /// <summary>换牌决定留下的是哪几张（卡牌 ID，硬币不算），按卡牌 ID 排好。</summary>
    public static List<string> Kept(Game game, PlayerTask task)
    {
        if (task is not ChooseTask pick) return new List<string>();
        return pick.Choices.Select(id => game.IdEntityDic.TryGetValue(id, out var entity) ? entity.Card.Id : "entity " + id)
            .Where(id => !ReplayCapture.IsCoin(id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
    }
}
