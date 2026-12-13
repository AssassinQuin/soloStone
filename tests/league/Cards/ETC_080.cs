using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

// 乐队经理精英牛头人酋长（ETC_080，引擎文件 Sets/League/ETC_080.cs）：4 费 4/4 中立传说。
// 「构筑时组建一支三张牌的乐队。战吼：发现其中一张！」乐队本身的规则（校验、一张一张拿走、属于玩家）在 SideboardProof。
internal static class ETC_080Proof
{
    private const string Id = "ETC_080";

    [GroupProof("card-ETC_080")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4 && card[GameTag.BATTLECRY] == 1
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            "E.T.C., Band Manager is a 4 mana 4/4 neutral legend with a Battlecry");
        Check(card.Power?.PowerTask is DecisionBattlecryTask && DeckbuildingRules.SlotCount(Id) == 3,
            "his Battlecry is a Discover, and his band holds three cards");

        var game = SideboardProof.NewGame(MechanicProof.Deck(Id), MechanicProof.Deck(),
            SideboardProof.Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.RemainingMana == 0 && player.BoardZone.Single().AttackDamage == 4 && player.BoardZone.Single().Health == 4,
            "played for his 4 mana as a 4/4");
        Check(MechanicProof.PendingOptions(game, player) == 3, "the Battlecry offers the three cards of the band");
        // 卡面说「Discover」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(player);
        MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, p => p.Card.Id == MechanicProof.Ogre);
        listener.Remove();
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Ogre })
            && SideboardProof.BandLeft(player).SequenceEqual(new[] { MechanicProof.Raptor, MechanicProof.Boar }),
            $"the discovered card is in hand and out of the band: hand [{string.Join(", ", MechanicProof.Hand(player))}], band [{string.Join(", ", SideboardProof.BandLeft(player))}]");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
