// 夜影花茶（VAC_404t1，引擎文件 Sets/League/VAC_404t1.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果；衍生物的证明不跑冒烟局，恐鳞 AT_063t 的同一条）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NightshadeTeaSecondProof
{
    private const string Id = "VAC_404t1";
    private const string Last = "VAC_404t2";
    private const string Taunt = MechanicProof.Taunt;   // 4 费 3/5 嘲讽

    [GroupProof("card-VAC_404t1")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SecondCupNeedsAMinionTarget();
        SecondCupDealsTwoAndTwoAndPoursTheLastOne();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.RARE,
            $"Nightshade Tea (2 Drinks left) is a 1 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} priest rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Deal $2 damage to a minion. Deal $2 damage to your hero. <i>(2 Drinks left!)</i>"), $"its text: {text}");
    }

    // 第二杯同样只能指定随从。
    private static void SecondCupNeedsAMinionTarget()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Taunt);
        MechanicProof.SetHand(player, Id);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id));
        Check(options.Length > 0 && options.All(t => t.Target is Minion),
            $"the second cup is offered only on minions ({options.Length} options)");
    }

    // 第二杯：随从吃 2、自己英雄吃 2，最后一杯进手牌。
    private static void SecondCupDealsTwoAndTwoAndPoursTheLastOne()
    {
        var game = ProofScaffold.NewGame(CardClass.PRIEST);
        var player = game.Player1;
        var minion = ProofScaffold.Summon(game.Player2, Taunt);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), minion);
        Check(minion.Damage == 2, $"the minion took 2 damage: {minion.Damage}");
        Check(player.Hero.Damage == 2, $"my hero took 2 damage: {player.Hero.Damage}");
        Check(ProofScaffold.CountIn(player, Last) == 1, "the second cup pours the last drink");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
