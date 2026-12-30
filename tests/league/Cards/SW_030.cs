// 货物保镖（SW_030，引擎文件 Sets/League/SW_030.cs）的逐卡 proof：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CargoGuardProof
{
    private const string Id = "SW_030";

    [GroupProof("card-SW_030")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        GainsArmorAtMyTurnEnd();
        OpponentTurnEndDoesNotPay();
        LeavesPlayStopsArmor();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.RARE,
            $"Cargo Guard is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} warrior rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("At the end of your turn, gain 3 Armor."), $"its text: {text}");
    }

    // 自己的回合结束 +3 甲：守卫在场，过回合后甲恰好是 3。
    private static void GainsArmorAtMyTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Check(player.Hero.Armor == 0, "the hero starts without armor");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        Check(player.Hero.Armor == 3, $"my turn's end paid 3 Armor: {player.Hero.Armor}");
    }

    // 对手的回合结束不响：我的回合结束甲 3，对手的回合结束甲不动，下一个我的回合结束再 +3。
    private static void OpponentTurnEndDoesNotPay()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.Hero.Armor == 3, $"the opponent's turn end does not pay: {player.Hero.Armor}");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Armor == 6, $"my next turn's end pays again: {player.Hero.Armor}");
    }

    // 离场即停：守卫在回合结束前被结算掉，就不再来甲。
    private static void LeavesPlayStopsArmor()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Id).Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 0, "the guard died before the turn's end");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Armor == 0, $"no armor after the guard left play: {player.Hero.Armor}");
    }

    // 冒烟：守卫加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完、守卫有打出。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("cargo-guard", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Cargo Guard was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
