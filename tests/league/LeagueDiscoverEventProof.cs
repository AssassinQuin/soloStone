using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 「在你发现一张牌后」的完整性：卡面文本说「发现」的联赛卡（wild.json 和 wild-patch.json 的行，代币、英雄技能、
// 附魔都在内），选完必须把选择按发现记（HistoryDiscoverId != 0），引擎的发现收口（DiscoverRealRules.Completed）
// 才发事件。持有权证据是 2026-12-13 的决定：游侠斥候（GDB_841）页 Notes——「if a card says "Discover" and the
// player picks a card, Rangari Scout generates a copy of that card」；Discover 页 Notes——玩家必须从给的牌里选一张。
// 检查分四路（各路都钉在机制自己的 proof 上）：
// 1. Power 图里看得见的配方，反射逐个分类：Func 配方在 DiscoverThenContinueTask.OfferPreparations 表里、
//    固定选项带 prepare、离线池（EffectContext.Discover 标记）、牌库/敌方牌库实体来源（DiscoverRealRules.Open 标记）、
//    上游 DiscoverTask（伪发现类型除外）；少一样就是不发事件的配方，扫描不过。
// 2. 现有实体选择（LeagueChoices）图里看不见，卡在自己的 Configure 里声明（LeagueChoices.DiscoverPick）。
// 3. 开选择的委托写在卡自己的任务 lambda 里、标记由 EffectContext.Discover 或 Facts.MarkDiscover 做的四张
//    （加尔鲁什的礼物 GIFT_07、古尔丹的礼物 GIFT_11、潮池学徒 VAC_304、校正版追踪术 DS1_184）：单列，
//    各自的 proof 钉「选完发一次、带着选中的那张」。
// 4. 没有自己选择的卡（游侠斥候 GDB_841 是监听者本尊、大主教奈丽 GDB_846 只换英雄技能）：单列。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueDiscoverEventProof
{
    // 第 3 路的单列表：开选择在 lambda 里，标记的出处写在注释里，事件由这张卡自己的 proof 钉。
    private static readonly Dictionary<string, string> LambdaOpened = new Dictionary<string, string>
    {
        ["GIFT_07"] = "EffectContext.Discover inside the card's own task (marked by EffectContext.Discover)",
        ["GIFT_11"] = "EffectContext.Discover inside the card's own task (marked by EffectContext.Discover)",
        ["VAC_304"] = "EffectContext.Discover inside the card's own task (marked by EffectContext.Discover)",
        ["DS1_184"] = "Facts.MarkDiscover where the corrected card opens its own choice (Sets/League/DS1_184.cs)",
    };

    // 第 4 路的单列表：卡面说「发现」但自己不开选择。
    private static readonly Dictionary<string, string> NoPickOfItsOwn = new Dictionary<string, string>
    {
        ["GDB_841"] = "Rangari Scout is the after-Discover listener itself; its trigger is pinned by card-GDB_841",
        ["GDB_846"] = "Exarch Naielle's Battlecry only replaces the Hero Power; the Tracking pick is GDB_846hp (checked as its own row)",
    };

    // 上游 DiscoverTask 里不按发现记的类型（DiscoverTask.IsDiscover 的四个例外）：卡面说「发现」的联赛卡不该用它们。
    private static readonly HashSet<DiscoverType> PseudoDiscoverTypes = new HashSet<DiscoverType> {
        DiscoverType.BRANCHING_PATHS, DiscoverType.BASIC_TOTEM, DiscoverType.ELEMENTAL_INVOCATION, DiscoverType.HEISTBARON_TOGWAGGLE
    };

    [GroupProof("league-discover-event")]
    internal static void Run()
    {
        // 注册表先建：单独跑这一个 proof 时它还不存在（同 league-versions 的写法），不建的话下面一条都查不到。
        Proof.Check(Cards.All.Any(), "the card registry is built");
        var rows = LeagueFacts.Cards.Overlay.Cards.Concat(LeagueFacts.Patch.Overlay.Cards)
            .Where(d => d.Text != null && d.Text.Contains("Discover"))
            .OrderBy(d => d.CardId, StringComparer.Ordinal).ToArray();
        Proof.Check(rows.Length > 0, "the league facts carry rows");

        var failures = new List<string>();
        int withRecipe = 0, declared = 0, lambda = 0, noPick = 0;
        foreach (var row in rows)
        {
            Card card = LeagueFacts.TryGetCorrected(row.CardId, out Card corrected) ? corrected : Cards.FromId(row.CardId);
            Proof.Check(card != null, "every Discover-text league row resolves to a card: " + row.CardId);
            Proof.Check(card.Implemented, row.CardId + " has a behaviour");
            var recipes = ClassifyRecipes(card, out List<string> kinds);
            bool unmarked = kinds.Any(k => k.StartsWith("UNMARKED", StringComparison.Ordinal));
            if (unmarked)
            {
                failures.Add($"{row.CardId}: unmarked discover recipe(s) [{string.Join(", ", kinds.Where(k => k.StartsWith("UNMARKED", StringComparison.Ordinal)))}]");
                continue;
            }
            if (kinds.Count > 0) { withRecipe++; continue; }
            if (LambdaOpened.TryGetValue(row.CardId, out _)) { lambda++; continue; }
            if (NoPickOfItsOwn.TryGetValue(row.CardId, out _)) { noPick++; continue; }
            if (LeagueChoices.MarksDiscover(card)) { declared++; continue; }
            failures.Add($"{row.CardId}: a Discover pick with no marking path (no recipe in the Power graph, not declared via LeagueChoices.DiscoverPick)");
        }
        if (failures.Count > 0)
            throw new Proof.Failure(failures.Count + " Discover-text league cards would not raise the after-Discover event: "
                + string.Join("; ", failures));

        // 声明只给卡面说「发现」的卡：反方向核对一遍（一张「选一张」的卡被声明成发现会凭空发事件）。
        var wrong = LeagueChoices.DeclaredDiscoverPicks
            .Select(assetId => Cards.All.FirstOrDefault(c => c.AssetId == assetId))
            .Where(c => c != null && !c.Text.Replace(" ", "").Contains("Discover", StringComparison.Ordinal)).ToList();
        Proof.Check(wrong.Count == 0, "LeagueChoices.DiscoverPick declared on cards whose text does not say Discover: "
            + string.Join(", ", wrong.Select(c => c.Id)));

        Console.WriteLine($"PASS league discover event: {rows.Length} Discover-text league cards checked"
            + $" ({withRecipe} with a marked recipe in the Power graph, {declared} declared via LeagueChoices,"
            + $" {lambda} opening inside their own task, {noPick} with no pick of their own)");
    }

    // 反射遍历 Power 图（Power、ISimpleTask、Trigger 和它们的集合；visited 挡住共享任务和环），
    // 把图里每个发现配方分类。kinds 是给打印看的分类（UNMARKED 开头的 failing）。
    private static int ClassifyRecipes(Card card, out List<string> kinds)
    {
        var discoveredTasks = new List<object>();
        Walk(card.Power, new HashSet<object>(), discoveredTasks);
        var offers = typeof(DiscoverThenContinueTask).GetField("OfferPreparations",
            BindingFlags.NonPublic | BindingFlags.Static);
        Proof.Check(offers != null, "DiscoverThenContinueTask.OfferPreparations is readable");
        var preparations = (IDictionary)offers.GetValue(null);
        var seen = new HashSet<object>();
        kinds = new List<string>();
        foreach (var task in discoveredTasks)
        {
            if (!seen.Add(task)) continue;
            if (task is DiscoverThenContinueTask discover)
            {
                object offersFunc = Field(discover, "_offers");
                object fixedOffers = Field(discover, "_fixedOffers");
                object poolFilter = Field(discover, "_poolFilter");
                object entitySource = Field(discover, "EntitySource");
                object wrapped = Field(discover, "_discover");
                object prep = Field(discover, "_fixedPrep");
                if (offersFunc != null)
                    kinds.Add(preparations.Contains(offersFunc) ? "func+preparation" : "UNMARKED func recipe (no OfferPreparations entry)");
                else if (fixedOffers != null)
                    kinds.Add(prep != null ? "fixed offers+preparation" : "UNMARKED fixed offers");
                else if (poolFilter != null) kinds.Add("offline pool (EffectContext.Discover marks)");
                else if (entitySource != null)
                {
                    var origin = (DiscoverEntitySource)entitySource;
                    bool marked = origin == DiscoverEntitySource.Deck || origin == DiscoverEntitySource.EnemyDeck
                        || origin == DiscoverEntitySource.EnemyDeckMinions;
                    kinds.Add(marked ? "entity source " + origin + " (DiscoverRealRules.Open marks)"
                        : "UNMARKED entity source " + origin + " (Open does not mark this origin)");
                }
                else if ((bool)Field(discover, "_companionRoster")) kinds.Add("UNMARKED companion roster (not a Discover at all)");
                else if (wrapped != null)
                    kinds.Add(IsMarkedLegacyDiscover((DiscoverTask)wrapped, out string why) ? "legacy DiscoverTask marks" : "UNMARKED legacy DiscoverTask: " + why);
                else kinds.Add("UNMARKED DiscoverThenContinueTask of no known shape");
            }
            else if (task is DiscoverTask legacy && !IsMarkedLegacyDiscover(legacy, out string reason))
                kinds.Add("UNMARKED legacy DiscoverTask: " + reason);
            else if (task is DiscoverTask) kinds.Add("legacy DiscoverTask marks");
        }
        return kinds.Count(k => !k.StartsWith("UNMARKED", StringComparison.Ordinal));
    }

    // 上游 DiscoverTask 的「这次选择算不算发现」：四个伪发现类型除外（DiscoverTask.IsDiscover 的例外名单）。
    private static bool IsMarkedLegacyDiscover(DiscoverTask task, out string why)
    {
        var type = (DiscoverType)Field(task, "_discoverType");
        why = type.ToString();
        return !PseudoDiscoverTypes.Contains(type);
    }

    // 深度优先：只走 Power、ISimpleTask、Trigger（含 MultiTrigger）这三种节点，字段和属性都看，
    // 集合（数组/列表）展开到元素。任务图里没有别的形态需要跟。
    // 私有字段要一层一层基类走（GetFields 不返回基类的私有字段，StateTaskList 的 _tasks 就漏了）。
    private static void Walk(object node, HashSet<object> visited, List<object> found)
    {
        if (node == null || !visited.Add(node)) return;
        if (node is DiscoverThenContinueTask || node is DiscoverTask) found.Add(node);
        // SuspendableTask 自己身上没有步骤：步骤登记在 EffectFrameRecipes 的注册表里（模块加载时），按配方键取回。
        if (node is SuspendableTask suspended)
            Follow(EffectFrameRecipes.Resolve(suspended.RecipeKey), visited, found);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        for (System.Type type = node.GetType(); type != null && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(flags))
            {
                if (field.IsStatic) continue;
                Follow(field.GetValue(node), visited, found);
            }
            foreach (var property in type.GetProperties(flags))
            {
                if (property.GetIndexParameters().Length > 0 || !property.CanRead || property.GetMethod == null
                    || property.GetMethod.IsStatic) continue;
                try { Follow(property.GetValue(node), visited, found); }
                catch (TargetInvocationException) { /* a getter that needs live state is not part of the task graph */ }
            }
        }
    }

    private static void Follow(object value, HashSet<object> visited, List<object> found)
    {
        if (value == null || value is string) return;
        if (value is Power || value is ISimpleTask || value is Trigger || value is LocationActivation)
        {
            Walk(value, visited, found);
            return;
        }
        if (value is IEnumerable enumerable)
            foreach (var item in enumerable) Follow(item, visited, found);
    }

    private static object Field(object instance, string name)
    {
        var field = instance.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Proof.Check(field != null, typeof(DiscoverThenContinueTask).Name + " still has the field " + name + " (the scan reads it)");
        return field.GetValue(instance);
    }
}
