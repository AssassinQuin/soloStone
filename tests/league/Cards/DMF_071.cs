// “赤烟”腾武（DMF_071，引擎文件 Sets/League/DMF_071.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TenwuoftheRedSmokeProof
{
    private const string Id = "DMF_071";

    [GroupProof("card-DMF_071")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ReturnsTargetToHandAtOneCost();
        CostIsBackNextTurn();
        NeedsFriendlyMinionTarget();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 2 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.LEGENDARY,
            $"Tenwu of the Red Smoke is a 2 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} rogue legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Return a friendly minion to your hand. It costs ("), $"its text: {text}");
    }

    // 把友方随从收回来：场上只剩腾武自己，手牌里的它是 1 费。
    private static void ReturnsTargetToHandAtOneCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var raptor = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), raptor);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id,
            $"only Tenwu stays on the board: {Board(player)}");
        var back = player.HandZone.Single(c => c.Card.Id == MechanicProof.Raptor);
        Check(back.Cost == 1, $"the returned Raptor costs 1 in hand: {back.Cost}");
    }

    // 降费只到本回合：过完一圈，收回来的随从恢复原费。
    private static void CostIsBackNextTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var raptor = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), raptor);
        Check(player.HandZone.Single(c => c.Card.Id == MechanicProof.Raptor).Cost == 1,
            "the returned Raptor costs 1 right after the battlecry");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(player.HandZone.Single(c => c.Card.Id == MechanicProof.Raptor).Cost == 2,
            $"next turn the discount is gone: {player.HandZone.Single(c => c.Card.Id == MechanicProof.Raptor).Cost}");
    }

    // 目标限友方随从：场上没有友方随从时整张牌打不出去，敌方的随从不给选。
    private static void NeedsFriendlyMinionTarget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id)).Length == 0,
            "no play is offered without a friendly minion on the board");
        var raptor = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id), raptor) != null,
            "the friendly raptor is offered as a target");
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id), foe.BoardZone[0]) == null,
            "the enemy ogre is not offered as a target");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("tenwu-of-the-red-smoke", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "the greedy mirror played Tenwu of the Red Smoke");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
