using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 雷纳索尔王子（E11）：规则在 Actions/DeckbuildingRules（ApplyStartingHealth 开局 40 血、Validate 拒收
// 雷纳索尔王子+裂魂者阿扎莉娜、ChangesDeckBuilding 把他挡在乐队外），卡上没有 Power。一条一个场景：
// 带他的牌表开局 40 血；伤害和治疗按 40 算；开局牌表里没有他的对局里打出一支什么都不改；
// 双卡牌表拒开（Validate 和建对局两处）；乐队拒收；环境统计里带他的牌表都是 40 张、镜像开局两边 40 血；最后冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RenathalProof
{
    private const string Id = "REV_018";
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    [GroupProof("renathal")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        StartsAt40();
        DamageAndHealing();
        NoChangeAfterwards();
        RefusedWithAzalina();
        NotInTheBand();
        MetaFileDecks();
        Smoke();
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private static List<Card> DeckOf(string card, int count) =>
        new List<Card> { Cards.FromId(card) }.Concat(Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), count - 1)).ToList();

    private static List<Card> Wisps(int count) => Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), count).ToList();

    // (a) 带他的 40 张牌表：那名玩家开局 40 血，对面还是 30。
    private static void StartsAt40()
    {
        var game = SideboardProof.NewGame(DeckOf(Id, 40), Wisps(30));
        Check(game.Player1.Hero.BaseHealth == 40 && game.Player1.Hero.Health == 40
            && game.Player2.Hero.BaseHealth == 30 && game.Player2.Hero.Health == 30,
            $"the deck with Prince Renathal starts at 40 Health, the other at 30: {game.Player1.Hero.Health} / {game.Player2.Hero.Health}");
    }

    // (b) 伤害和治疗都按 40 算：5 点打下去剩 35，一次 10 点的治疗回不到 40 以上。
    private static void DamageAndHealing()
    {
        var game = SideboardProof.NewGame(DeckOf(Id, 40), Wisps(30));
        var hero = game.Player1.Hero;
        MechanicProof.Damage(game, hero, 5);
        Check(hero.Health == 35, $"5 damage lands on the 40: {hero.Health}");
        hero.TakeHeal(Entity.FromCard(game.Player1, Cards.FromId(MechanicProof.Wisp)), 10);
        Check(hero.Health == 40 && hero.Damage == 0,
            $"healing stops at the 40, it does not pass it: {hero.Health} with {hero.Damage} damage left");
    }

    // (c) 开局牌表里没有他的对局：打出一支教不了血，他就是一张普通的 3/4。
    private static void NoChangeAfterwards()
    {
        var game = SideboardProof.NewGame(Wisps(30), Wisps(30));
        var player = game.Player1;
        Check(player.Hero.Health == 30, "the deck without Prince Renathal starts at 30");
        MechanicProof.SetHand(player, Id, MechanicProof.Raptor);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.BaseHealth == 30 && player.Hero.Health == 30,
            $"playing him in a game whose decks did not start with him changes nothing: {player.Hero.Health}");
        Check(player.BoardZone.Any(m => m.Card.Id == Id && m.AttackDamage == 3 && m.Health == 4),
            "he is in play as an ordinary 3/4");
    }

    // (d) 带雷纳索尔王子和裂魂者阿扎莉娜的牌表拒开：Validate 说出来，建对局也开不起来。
    private static void RefusedWithAzalina()
    {
        var both = DeckOf(Id, 29);
        both.Add(Cards.FromId(DeckbuildingRules.Azalina));
        string message = null;
        try { DeckbuildingRules.Validate(both.Select(c => c.Id), null, FormatType.FT_WILD, heroClass: CardClass.INVALID); }
        catch (InvalidOperationException e) { message = e.Message; }
        Check(message != null && message.Contains(Id) && message.Contains(DeckbuildingRules.Azalina),
            "Validate refuses a deck that holds both and names both cards: " + message);
        var mixed = DeckOf(Id, 40);
        mixed.Add(Cards.FromId(DeckbuildingRules.Azalina));
        try { SideboardProof.NewGame(mixed, Wisps(30)); }
        catch (InvalidOperationException e)
        {
            Check(e.Message.Contains(Id) && e.Message.Contains(DeckbuildingRules.Azalina),
                "building the game refuses the deck: " + e.Message);
            return;
        }
        Check(false, "a game whose decks hold both cards is refused");
    }

    // (e) 乐队拒收雷纳索尔王子（SideboardProof 的乐队校验里钉了同一条）。
    private static void NotInTheBand()
    {
        var deck = new[] { SideboardProof.Manager }.Concat(Enumerable.Repeat(MechanicProof.Wisp, 29)).ToArray();
        string message = null;
        try
        {
            DeckbuildingRules.Validate(deck, SideboardProof.Band(MechanicProof.Raptor, MechanicProof.Ogre, Id),
                FormatType.FT_WILD, heroClass: CardClass.INVALID);
        }
        catch (InvalidOperationException e) { message = e.Message; }
        Check(message?.Contains("Invalid deckbuilding sideboard") == true,
            "a band that holds Prince Renathal is refused: " + message);
    }

    // (f) 环境统计里带他的牌表都是 40 张；从中取一副开镜像，两边开局都是 40 血。
    private static void MetaFileDecks()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile))
            .Where(d => d.Cards.Any(c => c.Id == Id)).ToList();
        Check(decks.Count > 0, $"the meta file has deck lists with Prince Renathal: {decks.Count}");
        Check(decks.All(d => d.Cards.Count == 40),
            "every deck list that holds Prince Renathal has 40 cards: "
            + string.Join(", ", decks.Select(d => d.Cards.Count).Distinct()));
        var mirror = Runner.NewGame(new GameSpec(decks[0], decks[0], Seed: 1));
        Check(mirror.Player1.Hero.Health == 40 && mirror.Player2.Hero.Health == 40,
            $"the mirror game starts both heroes at 40: {mirror.Player1.Hero.Health} / {mirror.Player2.Hero.Health}");
        Console.WriteLine($"  meta file: {decks.Count} deck lists with Prince Renathal, all {decks[0].Cards.Count} cards;"
            + $" mirror at seed 1 starts {mirror.Player1.Hero.Health} / {mirror.Player2.Hero.Health}");
    }

    // 冒烟：环境统计里带他的一副牌表打 8 局贪心对镜子，局局要打完。按主牌里缺行为的卡从少到多取第一副
    // （2026-12-12 夜是 XL 血死骑 7ab521fada72，四十张全部有行为）；换了一副带缺口的，缺口照实打出来。
    private static void Smoke()
    {
        var ranked = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile))
            .Where(d => d.Cards.Any(c => c.Id == Id))
            .Select(d => new { Deck = d, Missing = d.Cards.Where(c => !c.Implemented).Select(c => c.Id).Distinct().ToList() })
            .OrderBy(r => r.Missing.Count).ToList();
        var deck = ranked[0];
        Console.WriteLine($"  renathal smoke deck: {deck.Deck.Id} ({deck.Deck.Name}), {deck.Missing.Count} cards without a behaviour: "
            + string.Join(", ", deck.Missing));
        var run = MechanicProof.SmokeList("renathal-" + deck.Deck.Id, deck.Deck, seeds: 8);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Prince Renathal was played in the mirror games");
        Console.WriteLine($"  renathal smoke: {run.Played.GetValueOrDefault(Id)} Prince Renathal plays in 8 greedy games");
    }
}
