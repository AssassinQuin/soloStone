using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LeagueSim;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 打出时判定的关键字和手里变形的几个机制（压轴、法力渴求、快速射击、熔锻、腐化、微型化/巨型化、绽放）的 proof 共用的写法。
// LeagueCardsProof 的那几个只认一号玩家、法力顶满，这里要摆法力、过回合、找手牌动作。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MechanicProof
{
    internal const string Wisp = "CS2_231";       // 0 费 1/1
    internal const string Raptor = "CS2_172";     // 2 费 3/2 野兽
    internal const string Boar = "CS2_171";       // 1 费 1/1 野兽
    internal const string Taunt = "CS2_179";       // 4 费 3/5 嘲讽，不是野兽（CS2_120 是野兽 River Crocolisk）
    internal const string Ogre = "CS2_200";       // 6 费 6/7
    internal const string Golem = "CS2_186";      // 7 费 7/7
    internal const string Coin = "GAME_005";

    // 冒烟局用的经典牌（各两张）：便宜的随从和法术，会送掉随从的也有。
    internal static readonly string[] Classics = {
        "CS2_027", Wisp, "CS2_168", Raptor, "CS2_179", Ogre, "CS2_120", "CS2_029", "CS2_023", "CS2_025", "CS2_024", "CS2_093", "CS2_087", Boar,
    };

    internal static void Check(bool condition, string message) => Proof.Check(condition, message);

    // 这几张卡都有行为，并且各登记了一次。
    internal static void Registered(params string[] ids)
    {
        foreach (string id in ids)
        {
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
            Check(EffectModules.LeagueVersions.Count(entry => entry.Id == id) == 1, id + " is registered exactly once");
        }
    }

    // 两边都是小精灵的牌表，一号玩家是猎人（GameConfig 的默认值）；开局到一号玩家的行动阶段。
    internal static Game NewGame() => NewGame(Enumerable.Repeat(Cards.FromId(Wisp), 30), Enumerable.Repeat(Cards.FromId(Wisp), 30));

    internal static Game NewGame(IEnumerable<Card> deck1, IEnumerable<Card> deck2) =>
        LeagueCardsProof.NewGame(true, deck1, deck2);

    // 摆法力：永久水晶 crystals，已经用了 used，没有临时的、没有锁住的。
    internal static void Mana(Controller player, int crystals, int used = 0)
    {
        player.BaseMana = crystals; player.UsedMana = used; player.TemporaryMana = 0; player.OverloadLocked = 0;
    }

    internal static void SetHand(Controller player, params string[] ids) => LeagueCardsProof.SetHand(player.Game, player, ids);

    internal static string[] Hand(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();
    internal static IPlayable InHand(Controller player, string id) => player.HandZone.Single(c => c.Card.Id == id);

    // player 现在能做的、来源是 source 的某一种动作；target 为 null 表示不带目标的那一个。
    internal static PlayerTask Find(Controller player, PlayerTaskType type, IPlayable source, ICharacter target = null) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == type && t.Source?.Id == source.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));

    internal static PlayerTask[] Finds(Controller player, PlayerTaskType type, IPlayable source) =>
        player.Options().Where(t => t.PlayerTaskType == type && t.Source?.Id == source.Id).ToArray();

    // 从手里打出 source（随从落在最左边）。
    internal static void Play(Controller player, IPlayable source, ICharacter target = null)
    {
        var task = Find(player, PlayerTaskType.PLAY_CARD, source, target);
        if (task == null)
            Console.WriteLine($"  no play of {source.Card.Id} with target {target?.Id ?? -1}; offered targets: "
                + string.Join(", ", Finds(player, PlayerTaskType.PLAY_CARD, source).Select(t => t.Target?.Id ?? -1).Distinct())
                + $"; heroes {player.Hero.Id}/{player.Game.Player2.Hero.Id}, mana {player.RemainingMana}");
        Check(task != null, "legal play missing: " + source.Card.Id);
        Check(player.Game.Process(task), "legal play rejected: " + source.Card.Id);
    }

    // 让 target 受 amount 点伤害（来源是一张不在场上的小精灵），然后结算一次。
    internal static void Damage(Game game, ICharacter target, int amount)
    {
        target.TakeDamage(Entity.FromCard(target.Controller, Cards.FromId(Wisp)), amount);
        game.DeathProcessingAndAuraUpdate();
    }

    // 让 player 的英雄获得 amount 点护甲值（来源是一张不在场上的小精灵；ArmorTask 没有来源就什么都不做）。
    internal static void Armor(Controller player, int amount) =>
        player.Hero.GainArmor(Entity.FromCard(player, Cards.FromId(Wisp)), amount);

    internal static void EndTurn(Controller player) => Check(player.Game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    // 挂着待回答的决定（发现续接的那种法术，写法同 LeagueDruidProof 的 Answer）：像玩家一样选一个，prefer 为 null 就选第一个。
    // 返回选中的实体。
    internal static IPlayable Answer(Game game, Controller player, Func<IPlayable, bool> prefer = null)
    {
        var pending = game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        Check(pending != null, "a decision is pending for " + player.Name);
        int[] ids = pending.Options.Select(o => o.EntityId).ToArray();
        Check(ids.Length > 0, "the decision offers at least one option");
        int pick = prefer == null ? ids[0] : ids.FirstOrDefault(id => prefer((IPlayable)game.IdEntityDic[id]));
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, player.Id, new[] { pick }), out var error), "answering through TryAnswer is accepted: " + error);
        return (IPlayable)game.IdEntityDic[pick];
    }

    // 挂着等回答的选择有几个选项。没有选择挂着的时候 GetPendingDecisions 也会列出当前玩家的「可选动作」，那一条不算。
    internal static int PendingOptions(Game game, Controller player) =>
        game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)?.Options.Count ?? 0;

    // 牌表从顶往下就是这些（不洗牌）；牌库里其余的位置用小精灵填满。
    internal static List<Card> Deck(params string[] idsTopDown) =>
        idsTopDown.Select(Cards.FromId).Concat(Enumerable.Repeat(Cards.FromId(Wisp), 30 - idsTopDown.Length)).ToList();

    // 把 id 这个英雄技能装到 player 的技能位上（引擎自己的替换任务），再点亮它自己的触发，同英雄牌打出时的做法。
    internal static void HeroPower(Controller player, string id)
    {
        new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId(id)).Process(player.Game, player, player.Hero, null);
        SabberStoneCore.Actions.HeroSwapRules.ActivateHeroPowerTrigger(player.Hero);
    }

    internal sealed class SmokeRun
    {
        public readonly int[] Outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        public readonly Dictionary<string, int> Played = new Dictionary<string, int>();
    }

    // 冒烟：deckIds 各两张凑 30 张，贪心策略打对镜子，先手轮流，局局要打完。observe 在每个动作执行之前看到它。
    internal static SmokeRun Smoke(string label, string[] deckIds, Action<Game, PlayerTask, SmokeRun> observe = null, int seeds = 8)
    {
        var counts = new Dictionary<int, int>();
        foreach (string id in deckIds) counts[Cards.FromId(id).AssetId] = counts.GetValueOrDefault(Cards.FromId(id).AssetId) + 2;
        var code = DeckSerializer.Serialize(new Deck {
            HeroDbfId = Cards.FromId("HERO_08").AssetId, CardDbfIds = counts, Format = FormatType.FT_WILD }, false);
        var deck = DeckList.FromCode(code, label + "-smoke", label + " smoke");
        Check(deck.Cards.Count == 30, $"the smoke deck holds 30 cards: {deck.Cards.Count}");
        return SmokeList(label, deck, observe, seeds);
    }

    // 同上，牌表是现成的。带副牌组的牌表只能从这里来：牌表字符串经 DeckList.FromCode 进来时没有副牌组，
    // 带乐队经理、齐利亚斯的牌表要从环境统计文件取（DeckList.FromMetaFile）。
    internal static SmokeRun SmokeList(string label, DeckList deck, Action<Game, PlayerTask, SmokeRun> observe = null, int seeds = 8)
    {
        var run = new SmokeRun();
        var clock = Stopwatch.StartNew();
        for (int seed = 1; seed <= seeds; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            bool trace = Environment.GetEnvironmentVariable("SOLOSTONE_TRACE_SMOKE") == $"{label}/{seed}";
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        run.Played[task.Source.Card.Id] = run.Played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    if (trace)
                        Console.WriteLine($"trace {game.Turn} {step} {Runner.Describe(task.Controller == game.Player1 ? 1 : 2, task, game)} "
                            + $"hp={game.Player1.Hero.Health}/{game.Player2.Hero.Health} deck={game.Player1.DeckZone.Count}/{game.Player2.DeckZone.Count} "
                            + $"fatigue={game.Player1.Hero.Fatigue}/{game.Player2.Hero.Fatigue}");
                    observe?.Invoke(game, task, run);
                }, check: true);
            Check(result.Finished, $"{label} mirror, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2, $"{label} mirror, seed {seed} finished without a result: {result.Error}");
            run.Outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  {label} mirror, {seeds} greedy games: player 1 won {run.Outcome[1]}, player 2 won {run.Outcome[2]}, tied {run.Outcome[0]}"
            + $" in {clock.Elapsed.TotalSeconds:F1} s; plays: {string.Join(", ", run.Played.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value))}");
        return run;
    }

    // 「在你发现一张牌后」的监听器（AfterDiscoverProof 同款，各张发现的卡共用）：挂在不在场上的实体上
    // （zone 摘除的坑，写法同 TitanProof.NotASpell），只认自己人的发现——按发现的人判，和引擎自己的触发
    // （Actions/DiscoverRules.AfterDiscover）同一个口径：选中的牌是对面的实体（西塔尔换牌的第二段）也算，
    // 记事件次数和最后一次选中的实体号。一张卡的 proof 用它钉「选完发一次、带着选中的那张」。
    internal sealed class DiscoverListener
    {
        public int Raised;
        public long LastSenderId;
        private readonly Trigger _trigger;

        internal DiscoverListener(Controller player)
        {
            _trigger = new Trigger(TriggerType.AFTER_DISCOVER)
            {
                TriggerSource = TriggerSource.FRIENDLY_EVENT_SOURCE,
                SingleTask = new CustomTask((g, c, s, t, k) => { Raised++; LastSenderId = t?.Id ?? 0; })
            }.Activate(Entity.FromCard(player, Cards.FromId(Wisp)));
        }

        internal void Remove() => _trigger?.Remove();
    }

    // 一段「这张卡的发现选完发事件」的共用断言：监听器挂着，选 prefer 的那张（null 就选第一张），
    // 恰好发一次、sender 是选中的那张。返回选中的实体。
    internal static IPlayable AnswerRaisesDiscoverEvent(Game game, Controller player, DiscoverListener listener,
        Func<IPlayable, bool> prefer = null)
    {
        int before = listener.Raised;
        var picked = Answer(game, player, prefer);
        Check(listener.Raised == before + 1, $"the pick raises the after-Discover event exactly once: {listener.Raised - before}");
        Check(listener.LastSenderId == picked.Id, $"the event carries the picked card: {listener.LastSenderId} vs {picked.Id}");
        return picked;
    }
}
