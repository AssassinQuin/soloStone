// 显眼的诱饵（ULD_706，引擎文件 Sets/League/ULD_706.cs，[LeagueCard] 自动注册）：6 费 5/5 中立史诗随从，
// 「亡语：每个玩家从手牌中召唤法力值消耗最低的随从。」断言：双方各召唤自己手里实付费最低的一只（含减费到 0 的）、
// 手里没有随从的那家不召唤、并列最低时每家一只、冒烟。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class ULD_706Proof
{
    private const string Id = "ULD_706";

    [GroupProof("card-ULD_706")]
    internal static void Run()
    {
        Check(Cards.FromId(Id).Implemented && Cards.FromId(Id).Power?.DeathrattleTask != null, "Blatant Decoy has a behaviour: a Deathrattle");
        Numbers();
        BothPlayersSummonTheirLowest();
        DiscountedMinionWinsOverPrintedCost();
        EmptyHandPlayerSkipped();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC && card[GameTag.DEATHRATTLE] == 1,
            $"Blatant Decoy is a 6 mana 5/5 neutral epic with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void BothPlayersSummonTheirLowest()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, MechanicProof.Ogre, MechanicProof.Boar); // 最低 1 费野猪
        MechanicProof.SetHand(opponent, MechanicProof.Taunt, MechanicProof.Wisp); // 最低 0 费精灵
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        Check(player.BoardZone.Count(m => m.Card.Id == MechanicProof.Boar) == 1,
            $"player 1 summoned their lowest (the 1-Cost Boar): {Board(player)}");
        Check(opponent.BoardZone.Count(m => m.Card.Id == MechanicProof.Wisp) == 1,
            $"player 2 summoned their lowest (the 0-Cost Wisp): {Board(opponent)}");
        Check(!player.HandZone.OfType<Minion>().Any(m => m.Card.Id == MechanicProof.Boar)
            && player.HandZone.OfType<Minion>().Any(m => m.Card.Id == MechanicProof.Ogre)
            && !opponent.HandZone.OfType<Minion>().Any(m => m.Card.Id == MechanicProof.Wisp)
            && opponent.HandZone.OfType<Minion>().Any(m => m.Card.Id == MechanicProof.Taunt),
            "each hand lost only its lowest minion; the rest stay");
    }

    // 手里有被减费到 0 的随从时，亡语按实付费选它：食人魔被减到 0 费，比卡面 1 费的野猪更便宜，
    // 被召唤的是食人魔（实机 game-2026_12_20_10_32_41-60 第 137 步：被减到 0 的恩佐斯被选中，卡面 2 费的假面狂欢者留在手里）。
    private static void DiscountedMinionWinsOverPrintedCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Ogre, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        var ogre = (Minion)MechanicProof.InHand(player, MechanicProof.Ogre);
        CostRules.AddModifier(ogre, EffectOperator.SUB, ogre.Card.Cost);
        Check(ogre.Cost == 0, $"the Ogre is cost-reduced to 0: {ogre.Cost}");
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        Check(player.BoardZone.Count(m => m.Card.Id == MechanicProof.Ogre) == 1,
            $"the discounted (0-Cost) Ogre is summoned over the cheaper-printed Boar: {Board(player)}");
        Check(player.HandZone.OfType<Minion>().Any(m => m.Card.Id == MechanicProof.Boar), "the 1-Cost Boar stays in hand");
    }

    private static void EmptyHandPlayerSkipped()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, MechanicProof.Boar);
        MechanicProof.SetHand(opponent); // 清掉对面的开局手牌：断言「什么都没召唤」。
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        Check(player.BoardZone.Count(m => m.Card.Id == MechanicProof.Boar) == 1, "player 1 summoned the Boar");
        Check(opponent.BoardZone.Count == 0, $"player 2 has an empty hand, nothing summoned: {Board(opponent)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("blatant-decoy", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Blatant Decoy was played in the smoke games");
        Console.WriteLine("  Blatant Decoy was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
