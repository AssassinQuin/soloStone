using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 追踪术（DS1_184，引擎文件 Sets/League/DS1_184.cs）：1 费猎人法术，卡表这一版的文本是「发现一张你牌库中的
// 牌」：选完发「在你发现一张牌后」，带着选中的那张，选中的进手牌，其余两张留在备选区（上游行为的原样，
// league-discover-event 的扫描把这一路单列，事件由这个 proof 钉）。卡表是唯一数据源，每一局都是这一个定义
// （2026-12-21 双版本退役）。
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
        Check(card.Text.Replace("<b>", "").Replace("</b>", "").Contains("Discover"),
            "the card plays the card-table text, which says Discover: " + card.Text);
        ThePickRaisesTheEvent();
        TheChoiceQuietWithoutAnAnswer();
    }

    // 对局：牌顶三张摆成已知的（放上去之后最上面是 Grunt，往下 Raptor、Boar），选 Raptor：
    // 事件一次、带着它；它进手牌，另外两张留在备选区（上游行为的原样，没有「弃掉」那一说）。
    private static void ThePickRaisesTheEvent()
    {
        var game = MechanicProof.NewGame();
        Check(game.WildLeague, "the league game uses the WildLeague rules");
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.PutOnTop(player, Boar, Raptor, Grunt);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 3, "Tracking offers the top three cards");
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, p => p.Card.Id == Raptor);
        listener.Remove();
        Check(MechanicProof.Hand(player).Contains(Raptor) && picked.Zone == player.HandZone,
            "the picked card is in the hand: " + string.Join(", ", MechanicProof.Hand(player)));
        var waiting = player.SetasideZone.Where(p => p.Card.Id == Boar || p.Card.Id == Grunt).ToList();
        Check(waiting.Count == 2, "the two rejected offers stay in the setaside zone as before: "
            + string.Join(", ", waiting.Select(p => p.Card.Id)));
    }

    // 卡面说「发现」，事件在答完选择才发：没答的选择不发。
    private static void TheChoiceQuietWithoutAnAnswer()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.PutOnTop(player, Boar, Raptor, Grunt);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 3, "the waiting Tracking offers the top three cards");
        var listener = new MechanicProof.DiscoverListener(player);
        Check(MechanicProof.PendingOptions(game, player) == 3 && listener.Raised == 0,
            "an unanswered Tracking choice raises no after-Discover event yet");
        listener.Remove();
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
