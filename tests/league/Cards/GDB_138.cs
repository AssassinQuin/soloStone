using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 神性圣契（GDB_138，引擎文件 Sets/League/GDB_138.cs）：4 费圣骑士史诗神圣法术，圣契，
// 「使一个随从获得+3/+3。如果此牌法力值消耗为（0）点，在你的回合结束时，将此牌移回你的手牌。」
// 一张牌一组断言：卡表数值、要有随从当目标、+3/+3、付完不是 0 时回合结束不回手、付完是 0 时回合结束回到手牌、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LibramOfDivinityProof
{
    private const string Id = "GDB_138", Buff = "GDB_138e", Return = "GDB_138e2";
    private const string Boar = MechanicProof.Boar, Coin = MechanicProof.Coin;

    [GroupProof("card-GDB_138")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Buff, Return);
        Numbers();
        ItNeedsAMinion();
        TheBuffWithoutTheReturn();
        TheReturnAtZeroCost();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 4 && card.Class == CardClass.PALADIN && card.Rarity == Rarity.EPIC
            && card[GameTag.SPELL_SCHOOL] == 5 && card.Text.Contains("+3/+3") && card.Text.Contains("hand"),
            $"Libram of Divinity is a 4 mana Paladin epic Holy spell: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        var buff = Cards.FromId(Buff);
        Check(buff.Type == CardType.ENCHANTMENT && buff.Text.Contains("+3/+3"), $"Divine Learnings is the enchantment: {buff.Type}, {buff.Text}");
        var back = Cards.FromId(Return);
        Check(back.Type == CardType.ENCHANTMENT && back.Text.Contains("end of your turn, get a Libram of Divinity"),
            $"the return is a trigger of its own: {back.Type}, {back.Text}");
    }

    // 场上没有随从就出不了；敌方的随从也算。
    private static void ItNeedsAMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var libram = MechanicProof.InHand(player, Id);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, libram) == null, "no legal play with no minion on the board");
        var enemyBoar = LeagueCardsProof.Summon(game.Player2, Boar);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, libram, enemyBoar) != null, "an enemy minion is a legal target");
    }

    // 10 颗水晶打出（付完不是 0）：野猪 4/4；回合结束，手里没有第二张神性圣契。
    private static void TheBuffWithoutTheReturn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Coin);
        var boar = LeagueCardsProof.Summon(player, Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), boar);
        Check(player.RemainingMana == 6 && boar.AttackDamage == 4 && boar.Health == 4, $"the Boar is 4/4: {boar.AttackDamage}/{boar.Health}");
        MechanicProof.EndTurn(player);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Coin }), $"no Libram comes back: {string.Join(", ", MechanicProof.Hand(player))}");
    }

    // 4 颗水晶打出，付完是 0：野猪 4/4；回合结束，手里回到一张神性圣契。
    private static void TheReturnAtZeroCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 4);
        MechanicProof.SetHand(player, Id, Coin);
        var boar = LeagueCardsProof.Summon(player, Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), boar);
        Check(player.RemainingMana == 0 && boar.AttackDamage == 4 && boar.Health == 4, $"the Boar is 4/4: {boar.AttackDamage}/{boar.Health}");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Coin }), "the hand has only the Coin until the end of the turn");
        MechanicProof.EndTurn(player);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Coin, Id }), $"the Libram is back in hand at the end of the turn: {string.Join(", ", MechanicProof.Hand(player))}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("libram-of-divinity", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Libram of Divinity was played in the smoke games");
        Console.WriteLine("  Libram of Divinity was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
