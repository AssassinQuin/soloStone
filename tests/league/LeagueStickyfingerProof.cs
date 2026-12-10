using System;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
// 狗头人黏指（DRG_082）的行为（M3 第一批任务 4）：战吼偷走对面英雄的武器。
// 登记在 Sets/DRG/DragonsCards.cs。同一实体换主装备，耐久保留；对面没武器空过。
internal static class LeagueStickyfingerProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("stickyfinger")]
    internal static void Run()
    {
        Stats();
        StealsTheEquippedWeapon();
        EmptyWithoutAWeapon();
        Console.WriteLine("PASS stickyfinger: the battlecry steals the opponent's weapon as the same entity with its"
            + " durability, and does nothing when there is none");
    }

    // 卡面数值与卡表一致（5 费 4/4）。
    private static void Stats()
    {
        var card = Cards.FromId("DRG_082");
        Check(card.Cost == 5 && card.ATK == 4 && card.Health == 4, "Kobold Stickyfinger is a 5-cost 4/4");
        Check(card.Implemented, "Kobold Stickyfinger is implemented");
    }

    // 对面装着武器时打出：同一个武器实体落到自己英雄身上，耐久不变，对面武器位空。
    private static void StealsTheEquippedWeapon()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_082");
        var mine = game.Player1;
        var theirs = game.Player2;
        var axe = Entity.FromCard(theirs, Cards.FromId("CS2_106")) as Weapon;
        theirs.Hero.AddWeapon(axe);
        int durability = axe.Durability;
        Check(theirs.Hero.Weapon == axe && durability > 0, "the opponent starts with a weapon");
        LeagueCardsProof.SetHand(game, mine, "DRG_082");
        mine.BaseMana = 10;
        LeagueCardsProof.Play(game, "DRG_082");
        Check(mine.Hero.Weapon == axe, "the stolen weapon is the same entity on my hero");
        Check(mine.Hero.Weapon.Durability == durability, "durability is preserved");
        Check(theirs.Hero.Weapon == null, "the opponent's weapon slot is empty");
        Check(mine.BoardZone.Any(m => m.Card.Id == "DRG_082"), "the Stickyfinger itself is on board");
    }

    // 对面没武器时打出：空过不抛异常，随从照常上场。
    private static void EmptyWithoutAWeapon()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_082");
        var mine = game.Player1;
        LeagueCardsProof.SetHand(game, mine, "DRG_082");
        mine.BaseMana = 10;
        LeagueCardsProof.Play(game, "DRG_082");
        Check(mine.Hero.Weapon == null, "nothing is equipped when the opponent has no weapon");
        Check(mine.BoardZone.Count == 1 && mine.BoardZone[0].Card.Id == "DRG_082",
            "the minion still arrives with an empty battlecry");
    }
}
