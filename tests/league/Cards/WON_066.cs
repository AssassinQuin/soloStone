using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 时光大盗姆诺兹多（WON_066，引擎文件 Sets/League/WON_066.cs）：7 费 6/6 牧师传说龙，「战吼：如果你的
// 牌库里没有相同的牌，则发现一张龙牌，并对所有其他随从造成等同于其法力值消耗的伤害。」
// 一张牌一组断言：卡表数值；重复牌表战吼空转（不开发现、无伤害）；无重复牌表开出三条龙的发现（列池）、
// 先作答再伤害：龙进手牌、两边的其他随吃等于龙费（entity.Cost）的伤害、姆诺兹多本尊不受伤；末尾冒烟
// （镜像局牌表有重复，战吼照文本空转）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MurozondProof
{
    private const string Id = "WON_066";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2
    private const string Wisp = MechanicProof.Wisp;       // 0 费 1/1

    [GroupProof("card-WON_066")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DuplicateDeckDoesNothing();
        NoDuplicateDeckDiscoversThenDamages();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 7 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.PRIEST && card[GameTag.CARDRACE] == (int)Race.DRAGON
            && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Murozond is a 7 mana 6/6 Priest Dragon legendary with Battlecry: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race tag {card[GameTag.CARDRACE]}");
    }

    private static void DuplicateDeckDoesNothing()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck("CS2_171", "CS2_171"), MechanicProof.Deck("CS2_029"));
        var p = game.Player1;
        LeagueCardsProof.Summon(game, Raptor);
        LeagueCardsProof.Summon(game, Wisp);
        LeagueCardsProof.Summon(game.Player2, Wisp);
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        Check(MechanicProof.PendingOptions(game, p) == 0, "a duplicate deck opens no discover");
        Check(p.BoardZone.Any(m => m.Card.Id == Wisp && m.Damage == 0) && p.BoardZone.Any(m => m.Card.Id == Id),
            "no minion was damaged: the battlecry did nothing");
        Check(game.Player2.BoardZone.Single(m => m.Card.Id == Wisp).Damage == 0, "the enemy minion is untouched");
        Check(p.HandZone.Count == 0, $"no dragon was added to the hand: [{string.Join(", ", MechanicProof.Hand(p))}]");
    }

    // 无重复牌表：摆两边的随从，打出，发现开三条（列出来），作答后龙进手牌、伤害跟着龙的费用结算。
    private static void NoDuplicateDeckDiscoversThenDamages()
    {
        var game = MechanicProof.NewGame(NoDuplicateDeck(), MechanicProof.Deck("CS2_029"));
        var p = game.Player1;
        var myWisp = LeagueCardsProof.Summon(game, Wisp);
        var raptor = LeagueCardsProof.Summon(game, Raptor);
        var theirWisp = LeagueCardsProof.Summon(game.Player2, Wisp);
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        int offered = MechanicProof.PendingOptions(game, p);
        Check(offered == 3, $"the discover offers three dragons: {offered}");
        Check(myWisp.Damage == 0 && theirWisp.Damage == 0, "the damage waits for the answer");

        var picked = MechanicProof.Answer(game, p);
        int cost = picked.Cost;
        Check(cost >= 1, $"the discovered dragon is in the hand costing {cost} (entity.Cost): zone {picked.Zone}");
        Check(picked.Zone == p.HandZone, "the discovered dragon went to the hand, it is not summoned");
        Check(myWisp.Zone == p.GraveyardZone, "my own other minion took the blast too and died");
        Check(theirWisp.Zone == game.Player2.GraveyardZone, "the enemy minion took the blast too and died");
        var raptorDamage = raptor.Zone == p.GraveyardZone ? (int?)null : raptor.Damage;
        Check(cost >= 2 ? raptorDamage == null : raptorDamage == cost,
            $"the 3/2 raptor took exactly the dragon's {cost} damage: {(raptorDamage == null ? "dead" : raptorDamage.ToString())}");
        var murozond = p.BoardZone.Single(m => m.Card.Id == Id);
        Check(murozond.Damage == 0, $"Murozond itself is not one of the 'other minions': {murozond.Damage}");
        Console.WriteLine("  the discover pool offered " + offered + " dragons; the pick cost " + cost);
    }

    // 三十张互不相同的经典专家级随从（按资产编号排，写法照 ULD_139 的 Deck30；本体经 SetHand 进手牌，
    // 不需要在牌表里）。
    private static List<Card> NoDuplicateDeck() => Cards.All
        .Where(c => c.Collectible && c.Type == CardType.MINION && c.Set == CardSet.EXPERT1)
        .DistinctBy(c => c.Identity).OrderBy(c => c.AssetId).Take(30).ToList();

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("murozond", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Murozond was played in the smoke games");
        Console.WriteLine("  Murozond was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
