using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 集市恶痞（ULD_327，引擎文件 Sets/League/ULD_327.cs，登记在 LeagueCards.cs）：5 费 3/5 的盗贼普通随从，突袭，
// 「战吼：随机将一张另一职业的随从牌置入你的手牌。」
// 一张牌一组断言：有行为、卡表数值（含定义里的突袭标签）、战吼恰好进一张牌且是另一职业的随从（不是本方职业、不是中立）、
// 记了展示来源、恶痞本体带突袭进场当回合可攻击、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ULD_327Proof
{
    private const string Id = "ULD_327";

    [GroupProof("card-ULD_327")]
    internal static void Run()
    {
        // 没有带指纹的联赛行，挂不了 [LeagueCard]，LeagueVersions 里没有它：登记唯一由卡表加载成功本身担保，
        // 照 ULD_208/ULD_177 的 proof 直接断言行为在。
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power?.PowerTask != null, "Bazaar Mugger has a behaviour: a Battlecry Power");
        Numbers();
        AddsAnotherClassMinion();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 3
            && card[GameTag.HEALTH] == 5 && card.Class == CardClass.ROGUE && card.Rarity == Rarity.RARE
            && card[GameTag.BATTLECRY] == 1 && card[GameTag.RUSH] == 1,
            $"Bazaar Mugger is a 5 mana 3/5 Rogue rare with Rush and a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, Rush {card[GameTag.RUSH]}");
    }

    // 打出恶痞：手里恰好多一张牌，是随从、不是猎人的也不是中立的，展示来源是恶痞；恶痞带突袭进场当回合可攻击。
    private static void AddsAnotherClassMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Check(player.HeroClass == CardClass.HUNTER, "Player1 is the Hunter by default");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 1, $"exactly one card was added to the hand: {player.HandZone.Count}");
        var added = player.HandZone.Last();
        Check(added.Card.Type == CardType.MINION && added.Card.Class != CardClass.HUNTER && added.Card.Class != CardClass.NEUTRAL,
            $"the pick is a minion from another class: {added.Card.Id} ({added.Card.Class})");
        var mugger = player.BoardZone[0];
        Check(mugger.Card.Id == Id && added[GameTag.DISPLAYED_CREATOR] == mugger.Id,
            "the pick records Bazaar Mugger as its displayed creator");
        Check(mugger[GameTag.RUSH] == 1 && mugger.IsRush && mugger.AttackableByRush,
            "Bazaar Mugger enters play with Rush and can attack this turn");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("bazaar-mugger", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bazaar Mugger was played in the smoke games");
        Console.WriteLine("  Bazaar Mugger was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
