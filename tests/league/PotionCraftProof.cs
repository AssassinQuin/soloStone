using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 制造自定义药水的规则场景（Actions/PotionCraftRules.cs，混调师 VAC_523 用它）。规则出处和引文在规则文件和卡文件的注释里；
// 这里断规则的两面：成分池每张都有行为、第二步排除第一步、两个效果在死亡结算之前按卡扎库斯的顺序走、
// 目标要求跟着成分走、满手烧掉。选中的成分是随机的：scenario 重开新局直到想要的成分被摆出来，
// 断言只钉性质，池的大小和内容只打印。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class PotionCraftProof
{
    private const string Mixologist = "VAC_523", Potion = "VAC_523t";
    private const string HeartOfFire = "CFM_621t2";    // 1 费成分：造成$3点伤害，要有目标
    private const string Kingsblood = "CFM_621t8";     // 1 费成分：抽一张牌
    private const string StonescaleOil = "CFM_621t3";  // 1 费成分：获得4点护甲值
    private const string Felbloom = "CFM_621t4";       // 1 费成分：对所有随从造成$2点伤害
    private const string Netherbloom = "CFM_621t10";   // 1 费成分：召唤一个2/2的恶魔
    private const string Goldthorn = "CFM_621t6";      // 1 费成分：使你的所有随从获得+2生命值
    private const string Wisp = MechanicProof.Wisp;

    [GroupProof("potion-craft")]
    internal static void Run()
    {
        ThePoolIsTheEngineOnes();
        TheTwoPicksAndThePotion();
        TheEffectsRunBeforeDeathsAreChecked();
        TheSummonComesBeforeTheHealth();
        ATargetedPairNeedsATarget();
        AnUntargetedPairNeedsNoTarget();
        AFullHandBurnsThePotion();
    }

    // 引擎自己的进程里问清楚：卡扎库斯的 1 费成分（混调师两次选成分的池）每张都在注册表里、都有行为。池的大小和内容打印不钉死。
    private static void ThePoolIsTheEngineOnes()
    {
        IReadOnlyList<Card> pool = PotionCraftRules.Ingredients;
        Console.WriteLine($"  the craft's ingredient pool ({pool.Count}): "
            + string.Join(", ", pool.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal)));
        Proof.Check(pool.Count >= 4, "a two-pick craft with three offers per pick needs at least four ingredients: " + pool.Count);
        foreach (Card card in pool)
            Proof.Check(card != null && card.Type == CardType.SPELL && card.Cost == 1 && card.Implemented
                    && card.Power?.PowerTask != null,
                $"the pool card {card?.Id} is an implemented 1-Cost spell with a behaviour");
    }

    // 两步选择的形状（12 局）：每步三个、互不相同、都来自成分池；第二步里没有第一步选中的那个（没选中的可以再出现，不断言反例）；
    // 答完两次选择，成品药水在手里。
    private static void TheTwoPicksAndThePotion()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var (_, player, potion) = CraftToTheEnd(Pick.Any, Pick.Any, seedOffset: seed * 7);
            Proof.Check(potion != null && potion.Zone.Type == Zone.HAND && potion.Card.Id == Potion,
                $"seed {seed}: the craft ends with the potion in hand: {potion?.Card.Id} in {potion?.Zone.Type}");
            Proof.Check(potion.Card.Cost == 1, $"the crafted potion costs 1: {potion.Card.Cost}");
        }
    }

    // 两个效果在死亡结算之前都走完（Kazakus 页的原话例子）：邪能花+金棘草打在 1/1 的小精灵上，它以 1 点生命活下来。
    private static void TheEffectsRunBeforeDeathsAreChecked()
    {
        var (game, player, potion) = CraftToTheEnd(Pick.Id(Felbloom), Pick.Id(Goldthorn));
        var wisp = LeagueCardsProof.Summon(player, Wisp);
        game.DeathProcessingAndAuraUpdate();
        PlayPotion(player, potion);
        Proof.Check(player.BoardZone.Contains(wisp) && wisp.Health == 1 && !wisp.IsDead,
            $"the 1/1 Wisp took the 2 damage and then the +2 Health, deaths checked after both: Health {wisp.Health}");
    }

    // 召唤在金棘草之前（「in the more beneficial order: before Goldthorn」）：虚空花+金棘草，召出的 2/2 恶魔吃到 +2 生命成 2/4。
    private static void TheSummonComesBeforeTheHealth()
    {
        var (game, player, potion) = CraftToTheEnd(Pick.Id(Netherbloom), Pick.Id(Goldthorn));
        game.DeathProcessingAndAuraUpdate();
        PlayPotion(player, potion);
        var demon = player.BoardZone.FirstOrDefault(m => m.Card.Id == "CFM_621_m4");
        Proof.Check(demon != null, "the Netherbloom demon is summoned: "
            + string.Join(",", player.BoardZone.Select(m => m.Card.Id)));
        Proof.Check(demon.AttackDamage == 2 && demon.Health == 4,
            $"the summoned 2/2 Demon is given the +2 Health after it enters: {demon.AttackDamage}/{demon.Health}");
    }

    // 有火焰之心的一对要有目标（火焰之心+皇血草）：不带目标的打法不存在，对着敌方英雄打出是 3 点伤害。
    private static void ATargetedPairNeedsATarget()
    {
        var (game, player, potion) = CraftToTheEnd(Pick.Id(HeartOfFire), Pick.Id(Kingsblood));
        var foe = game.Player2;
        Proof.Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, potion) == null,
            "the potion with Heart of Fire lists no play without a target");
        var targeted = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, potion, foe.Hero);
        Proof.Check(targeted != null, "the potion with Heart of Fire may target the enemy hero");
        int before = foe.Hero.Health;
        Proof.Check(game.Process(targeted), "the targeted play is accepted");
        Proof.Check(foe.Hero.Health == before - 3, $"Heart of Fire deals its 3 damage through the potion: {before - foe.Hero.Health}");
    }

    // 没有火焰之心的一对不需要目标（皇血草+石鳞鱼油：抽一张牌、4 点护甲值），引擎也不给它带目标的打法。
    private static void AnUntargetedPairNeedsNoTarget()
    {
        var (game, player, potion) = CraftToTheEnd(Pick.Id(Kingsblood), Pick.Id(StonescaleOil));
        PlayerTask[] plays = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, potion);
        Proof.Check(plays.Length == 1 && plays[0].Target == null,
            $"the potion without Heart of Fire offers exactly one untargeted play: {plays.Length}");
        int hand = player.HandZone.Count;
        int armor = player.Hero.Armor;
        Proof.Check(game.Process(plays[0]), "the untargeted play is accepted");
        // 药水离开了手牌，皇血草抽的那张顶上：手牌张数不变，药水不在手里。
        Proof.Check(player.HandZone.Count == hand && player.HandZone.All(c => c.Card.Id != Potion),
            $"Kingsblood draws its card as the potion leaves the hand: hand {hand} -> {player.HandZone.Count}");
        Proof.Check(player.Hero.Armor == armor + 4, $"Stonescale Oil gives its 4 Armor: {armor} -> {player.Hero.Armor}");
    }

    // 满手时制造出的药水像任何进满手的牌一样烧掉（读法：两个页面都没有写满手的情况）。
    private static void AFullHandBurnsThePotion()
    {
        var (game, player, potion) = CraftToTheEnd(Pick.Any, Pick.Any, fullHand: true);
        Proof.Check(potion == null, "with a full hand nothing of the potion is in the hand");
        Proof.Check(player.HandZone.Count == 10 && player.HandZone.All(c => c.Card.Id != Potion),
            $"with a full hand the crafted potion is burnt on its way in: hand {player.HandZone.Count}");
        Proof.Check(player.GraveyardZone.Any(c => c.Card.Id == Potion), "the burnt potion is in the graveyard");
    }

    internal sealed class Pick
    {
        internal static readonly Pick Any = new Pick(null);
        internal static Pick Id(string id) => new Pick(Cards.FromId(id).AssetId);
        private Pick(int? asset) => Asset = asset;
        internal readonly int? Asset;
        internal bool Matches(Card card) => Asset == null || card.AssetId == Asset;
    }

    // 打出混调师并答完两次选择；first/second 指定想要哪个成分（想要的没被摆出来就换一副牌重来）。
    // fullHand 为真时开局手牌就是十张、第二步之前再抽一张垫满。返回成品药水（fullHand 时为 null，牌烧掉了）。
    // 卡牌自己的 proof（Cards/VAC_523）也用它，所以是 internal。seedOffset 让几局之间换种子。
    internal static (Game, Controller, IPlayable) CraftToTheEnd(Pick first, Pick second, bool fullHand = false, int seedOffset = 0)
    {
        for (int attempt = 0; attempt < 300; attempt++)
        {
            // 换种子换出牌：MechanicProof.NewGame 的种子是定死的 1，重开多少局摆出来的成分都不会变。
            var game = NewCraftGame(1000 + seedOffset + attempt);
            var player = game.Player1;
            if (fullHand)
                MechanicProof.SetHand(player, new[] { Mixologist }.Concat(Enumerable.Repeat(Wisp, 9)).ToArray());
            else
                MechanicProof.SetHand(player, Mixologist);
            MechanicProof.Mana(player, 10);
            MechanicProof.Play(player, MechanicProof.InHand(player, Mixologist));
            List<Card> offers = Offers(player);
            PrintOffers("first", offers);
            Proof.Check(offers.Count == 3 && offers.Select(o => o.AssetId).Distinct().Count() == 3,
                $"the first pick offers three distinct ingredients: {offers.Count}");
            Card picked = offers.FirstOrDefault(first.Matches);
            if (picked == null) continue;
            MechanicProof.Answer(game, player, o => o.Card.AssetId == picked.AssetId);
            List<Card> secondOffers = Offers(player);
            PrintOffers("second", secondOffers);
            Proof.Check(secondOffers.Count == 3 && secondOffers.Select(o => o.AssetId).Distinct().Count() == 3,
                $"the second pick offers three distinct ingredients: {secondOffers.Count}");
            Proof.Check(secondOffers.All(o => o.AssetId != picked.AssetId),
                "the second pick does not offer the ingredient picked first");
            Card secondPicked = secondOffers.FirstOrDefault(second.Matches);
            if (secondPicked == null) continue;
            if (fullHand) Generic.Draw(player);
            MechanicProof.Answer(game, player, o => o.Card.AssetId == secondPicked.AssetId);
            IPlayable potion = player.HandZone.FirstOrDefault(c => c.Card.Id == Potion);
            if (!fullHand)
                Proof.Check(potion != null, "the crafted potion is in the hand: " + string.Join(",", MechanicProof.Hand(player)));
            return (game, player, potion);
        }
        throw new Proof.Failure("no game offered the wanted ingredients in 300 attempts");
    }

    // 自己开一局（两边都是小精灵，联赛卡表加载），种子自己给：LeagueCardsProof.NewGame 的种子定死是 1。
    private static Game NewCraftGame(int seed)
    {
        var game = new Game(new SabberStoneCore.Config.GameConfig {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList() });
        game.StartGame();
        return game;
    }

    private static List<Card> Offers(Controller player) =>
        player.Choice.Choices.Select(id => player.Game.IdEntityDic[id].Card).ToList();

    private static void PrintOffers(string step, List<Card> offers) =>
        Console.WriteLine($"  {step} pick offers: {string.Join(", ", offers.Select(o => o.Id))}");

    private static void PlayPotion(Controller player, IPlayable potion)
    {
        var play = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, potion);
        Proof.Check(play != null, "the crafted potion is playable without a target");
        Proof.Check(player.Game.Process(play), "the potion play is accepted");
    }
}
