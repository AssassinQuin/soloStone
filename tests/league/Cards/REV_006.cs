// 可疑的海盗（REV_006，引擎文件 Sets/League/REV_006.cs）的逐卡 proof：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class SuspiciousPirateProof
{
    private const string Id = "REV_006";

    [GroupProof("card-REV_006")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OffersThreeWeaponsAndKeepsOne();
        ASecondBattlecryChecksAgain();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.RARE,
            $"Suspicious Pirate is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} warrior rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Discover a weapon. If your opponent guesses your "),
            $"its text: {text}");
    }

    // 战吼开三选一的武器发现：三张全是武器、互不相同；选完选中的那张进手；对手的猜最多赔一张复制，
    // 且赔的必然就是所选那张（猜按引擎自动决定口径 1/3 随机，种子钉死落点，proof 钉形状不钉中不中）。
    private static void OffersThreeWeaponsAndKeepsOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        string[] offers = Offers(game, player);
        Check(MechanicProof.PendingOptions(game, player) == 3 && offers.Length == 3 && offers.Distinct().Count() == 3,
            $"the battlecry offers three distinct weapons: {string.Join(", ", offers)}");
        Check(offers.All(o => Cards.FromId(o).Type == CardType.WEAPON),
            "every offer is a weapon: " + string.Join(", ", offers));
        Check(offers.All(o => Cards.FromId(o).Implemented),
            "every offer is an implemented card: " + string.Join(", ", offers));
        var chosen = MechanicProof.Answer(game, player);
        Check(chosen.Card.Type == CardType.WEAPON && player.HandZone.Any(c => c.Card.Id == chosen.Card.Id),
            $"the chosen weapon went to my hand: {chosen.Card.Id}");
        var copies = foe.HandZone.Where(c => c.Card.Type == CardType.WEAPON).ToList();
        Check(copies.Count <= 1 && copies.All(c => c.Card.Id == chosen.Card.Id),
            $"the guess paid at most one copy and it is the chosen weapon: {copies.Count} for {chosen.Card.Id}");
    }

    // 同一局里第二张可疑的海盗：猜的落点换了一段随机流，形状照旧——每张战吼最多赔一张所选武器的复制。
    private static void ASecondBattlecryChecksAgain()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        PlayAndAnswer(game, player, out string firstChoice);
        var firstCopies = foe.HandZone.Where(c => c.Card.Type == CardType.WEAPON).ToList();
        Check(firstCopies.Count <= 1, $"the first guess paid at most one copy: {firstCopies.Count}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        PlayAndAnswer(game, player, out string secondChoice);
        var copies = foe.HandZone.Where(c => c.Card.Type == CardType.WEAPON).ToList();
        Check(copies.Count <= 2, $"two guesses paid at most two copies: {copies.Count}");
        Check(copies.All(c => c.Card.Id == firstChoice || c.Card.Id == secondChoice),
            "every paid copy is one of the two chosen weapons: " + string.Join(", ", copies.Select(c => c.Card.Id)));
    }

    // 打出可疑的海盗并按优先序答掉发现选择，所选武器 ID 落到 chosen。
    private static void PlayAndAnswer(Game game, Controller player, out string chosen)
    {
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        string[] offers = Offers(game, player);
        Check(MechanicProof.PendingOptions(game, player) == 3 && offers.Length == 3,
            $"the battlecry offers three weapons: {string.Join(", ", offers)}");
        var picked = MechanicProof.Answer(game, player);
        chosen = picked.Card.Id;
    }

    // 冒烟：可疑的海盗加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完、海盗有打出。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("suspicious-pirate", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Suspicious Pirate was played in the smoke games");
    }

    // 挂着的选择给出的牌 ID（写法同 MechanicProof.Answer 的查找）。
    private static string[] Offers(Game game, Controller player) =>
        game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)
            ?.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray() ?? Array.Empty<string>();

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
