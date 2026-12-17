using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 骨网之卵（SCH_147，引擎文件 Sets/League/SCH_147.cs）：2 费 0/2 的术士随从，「亡语：召唤两只2/1的蜘蛛。
// 如果你弃掉这张牌，触发其亡语。」衍生物骨网蜘蛛（SCH_147t）：1 费 2/1 的野兽白板。
// 断言：卡表数值、亡语在死掉的位置召唤两只、满场时能放几只放几只、从手里弃掉也触发亡语、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SCH_147Proof
{
    private const string Id = "SCH_147";
    private const string Spider = "SCH_147t";
    private const string Filler = "CS2_120";   // River Crocolisk, a vanilla 2/3 beast

    [GroupProof("card-SCH_147")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Spider);
        Numbers();
        DeathSummonsAtItsPosition();
        FullBoardTrims();
        DiscardTriggersItsDeathrattle();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        MechanicProof.Check(card.Cost == 2, $"cost: {card.Cost}");
        MechanicProof.Check(card[GameTag.ATK] == 0, $"attack: {card[GameTag.ATK]}");
        MechanicProof.Check(card[GameTag.HEALTH] == 2, $"health: {card[GameTag.HEALTH]}");
        var spider = Cards.FromId(Spider);
        MechanicProof.Check(spider.Cost == 1, $"spider cost: {spider.Cost}");
        MechanicProof.Check(spider[GameTag.ATK] == 2, $"spider attack: {spider[GameTag.ATK]}");
        MechanicProof.Check(spider[GameTag.HEALTH] == 1, $"spider health: {spider[GameTag.HEALTH]}");
    }

    private static void DeathSummonsAtItsPosition()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Damage(game, player.BoardZone[0], 2);
        MechanicProof.Check(player.BoardZone.Count == 2, $"two spiders take the board: {player.BoardZone.Count}");
        MechanicProof.Check(player.BoardZone.All(m => m.Card.Id == Spider), "both summoned are spiders");
        MechanicProof.Check(player.BoardZone[0].ZonePosition == 0, $"first spider where the egg died: {player.BoardZone[0].ZonePosition}");
    }

    private static void FullBoardTrims()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, Filler);
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Check(player.BoardZone.Count == 7, $"full board before the egg dies: {player.BoardZone.Count}");
        MechanicProof.Damage(game, player.BoardZone[6], 2);
        MechanicProof.Check(player.BoardZone.Count == 7, $"one slot was the egg's, one spider fits: {player.BoardZone.Count}");
        MechanicProof.Check(player.BoardZone.Count(m => m.Card.Id == Spider) == 1, "exactly one spider was summoned");
    }

    private static void DiscardTriggersItsDeathrattle()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Id);
        var egg = MechanicProof.InHand(player, Id);
        MechanicProof.Check(Generic.DiscardBlock(player, egg), "the discard is accepted");
        game.ProcessTasks();
        MechanicProof.Check(player.BoardZone.Count == 2, $"discarding from hand summons too: {player.BoardZone.Count}");
        MechanicProof.Check(player.BoardZone.All(m => m.Card.Id == Spider), "both from the discard are spiders");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("boneweb-egg", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        MechanicProof.Check(run.Played.GetValueOrDefault(Id) > 0, "Boneweb Egg was played in the smoke games");
        Console.WriteLine("  Boneweb Egg was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }
}
