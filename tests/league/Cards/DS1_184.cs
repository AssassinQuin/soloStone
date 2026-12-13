using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 追踪术（DS1_184，引擎文件 Sets/League/DS1_184.cs）：1 费猎人法术。联赛用的是校正版（卡表这一版的文本是
// 「发现一张你牌库中的牌」）：选完发「在你发现一张牌后」，带着选中的那张，选中的进手牌，其余两张留在备选区
// （上游行为的原样，-league-discover-event 的扫描把这一路单列，事件由这个 proof 钉）。普通对局的原卡还是
// 上游的旧行为（「看三张、抽一张」），选择不按发现记、不发事件——两面都钉。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DS1_184Proof
{
    private const string Id = "DS1_184";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor, Grunt = MechanicProof.Taunt;

    [GroupProof("card-DS1_184")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Cost == 1 && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER,
            $"Tracking is a 1 mana Hunter spell: {card.Cost} mana, {card.Type}, {card.Class}");
        Check(LeagueFacts.TryGetCorrected(Id, out var corrected) && corrected.Text.Replace("<b>", "").Replace("</b>", "").Contains("Discover"),
            "the league games play the corrected copy whose card table text says Discover: " + corrected.Text);
        TheLeaguePickRaisesTheEvent();
        ThePlainGameKeepsTheOldChoiceQuiet();
    }

    // 联赛对局：牌顶三张摆成已知的（放上去之后最上面是 Grunt，往下 Raptor、Boar），选 Raptor：
    // 事件一次、带着它；它进手牌，另外两张留在备选区（上游行为的原样，没有「弃掉」那一说）。
    private static void TheLeaguePickRaisesTheEvent()
    {
        var game = MechanicProof.NewGame();
        Check(game.WildLeague, "the league game uses the WildLeague rules");
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.PutOnTop(player, Boar, Raptor, Grunt);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 3, "the corrected Tracking offers the top three cards");
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, p => p.Card.Id == Raptor);
        listener.Remove();
        Check(MechanicProof.Hand(player).Contains(Raptor) && picked.Zone == player.HandZone,
            "the picked card is in the hand: " + string.Join(", ", MechanicProof.Hand(player)));
        var waiting = player.SetasideZone.Where(p => p.Card.Id == Boar || p.Card.Id == Grunt).ToList();
        Check(waiting.Count == 2, "the two rejected offers stay in the setaside zone as before: "
            + string.Join(", ", waiting.Select(p => p.Card.Id)));
    }

    // 普通对局用原卡（旧行为）：同样的选择照常答，但不按发现记、不发事件。
    private static void ThePlainGameKeepsTheOldChoiceQuiet()
    {
        var game = LeagueCardsProof.NewGame(false, Id);
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.PutOnTop(player, Boar, Raptor, Grunt);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 3, "the plain Tracking offers the top three cards");
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Raptor);
        listener.Remove();
        Check(listener.Raised == 0, $"the plain game's Tracking choice raises no after-Discover event: {listener.Raised}");
        Check(picked.Zone == player.HandZone, "the pick was delivered all the same");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
