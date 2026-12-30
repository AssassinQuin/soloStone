// 血帆征兵员（VAC_430，引擎文件 Sets/League/VAC_430.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class BloodsailRecruiterProof
{
    private const string Id = "VAC_430";

    [GroupProof("card-VAC_430")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OffersThreePiratesAndKeepsOne();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 2 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 1
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON,
            $"Bloodsail Recruiter is a 2 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Discover a Pirate."), $"its text: {text}");
    }

    // 战吼开三选一：三张全是海盗、互不相同、都已实现；选完选中的那张进手。
    private static void OffersThreePiratesAndKeepsOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        string[] offers = Offers(game, player);
        Check(MechanicProof.PendingOptions(game, player) == 3 && offers.Length == 3,
            $"the battlecry offers three cards: {string.Join(", ", offers)}");
        Check(offers.Distinct().Count() == 3, "the three offers are distinct cards: " + string.Join(", ", offers));
        Check(offers.All(o => Cards.FromId(o).IsRace(Race.PIRATE)),
            "every offer is a Pirate: " + string.Join(", ", offers));
        Check(offers.All(o => Cards.FromId(o).Implemented),
            "every offer is an implemented card: " + string.Join(", ", offers));
        var chosen = MechanicProof.Answer(game, player);
        Check(chosen.Card.IsRace(Race.PIRATE) && player.HandZone.Count == 1
            && player.HandZone.Any(c => c.Card.Id == chosen.Card.Id),
            $"the chosen pirate went to hand: {chosen.Card.Id}");
    }

    // 冒烟：征兵员加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完、征兵员有打出。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("bloodsail-recruiter", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bloodsail Recruiter was played in the smoke games");
    }

    // 挂着的选择给出的牌 ID（写法同 MechanicProof.Answer 的查找）。
    private static string[] Offers(Game game, Controller player) =>
        game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)
            ?.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray() ?? Array.Empty<string>();

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
