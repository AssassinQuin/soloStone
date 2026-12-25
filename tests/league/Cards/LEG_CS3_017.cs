using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 甘尔葛战刃铸造师（LEG_CS3_017，引擎文件 Sets/League/LEG_CS3_017.cs）的逐卡证明：卡表数值、卡面文本、
// 流放判定（左端/右端成立、中间不成立）、英雄 +3 攻击的结算与到期（回合结束清零、两次流放叠到 +6），
// 末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GanargGlaivesmithProof
{
    private const string Id = "LEG_CS3_017";

    [GroupProof("card-LEG_CS3_017")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        LeftEdgeGrantsThreeAttack();
        RightEdgeGrantsThreeAttack();
        MiddleGrantsNothing();
        TwoOutcastsStackToSix();
        ExpiresAtEndOfTurn();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.COMMON
            && card.GetRawRace() == Race.DEMON && card[GameTag.OUTCAST] == 1,
            $"Gan'arg Glaivesmith is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} Demonhunter common Demon with Outcast: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Clean(card.Text).Contains("Outcast: Give your hero +3 Attack this turn."), $"its text: {Clean(card.Text)}");
    }

    private static void LeftEdgeGrantsThreeAttack()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Check(player.Hero.AttackDamage == 0, "setup: the hero has no attack");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp, MechanicProof.Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.AttackDamage == 3, $"played from the left edge, hero gained 3: {player.Hero.AttackDamage}");
        var minion = player.BoardZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == Id);
        Check(minion != null && minion.AttackDamage == 3 && minion.Health == 3, "the minion itself entered play at 3/3");
    }

    private static void RightEdgeGrantsThreeAttack()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, MechanicProof.Wisp, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.AttackDamage == 3, $"played from the right edge, hero gained 3: {player.Hero.AttackDamage}");
    }

    private static void MiddleGrantsNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, MechanicProof.Wisp, Id, MechanicProof.Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.AttackDamage == 0, $"played from the middle, no gain: {player.Hero.AttackDamage}");
        Check(player.BoardZone.OfType<Minion>().Any(m => m.Card.Id == Id), "the minion still entered play");
    }

    // 一回合两次流放叠两份 +3：第二张打完后手里只剩它自己，两端都是它，流放成立。
    private static void TwoOutcastsStackToSix()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Id);
        MechanicProof.Play(player, player.HandZone.First(m => m.Card.Id == Id));   // 两张同卡，InHand 的 Single 会撞多
        Check(player.Hero.AttackDamage == 3, $"first outcast: 3: {player.Hero.AttackDamage}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));               // 打完一张后只剩它自己
        Check(player.Hero.AttackDamage == 6, $"second outcast stacked to 6: {player.Hero.AttackDamage}");
    }

    // 「本回合」在回合结束清掉：对面行动时英雄攻击回到 0。
    private static void ExpiresAtEndOfTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.AttackDamage == 3, $"outcast granted 3: {player.Hero.AttackDamage}");
        MechanicProof.EndTurn(player);
        Check(player.Hero.AttackDamage == 0, $"the attack expired at end of turn: {player.Hero.AttackDamage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ganarg-glaivesmith-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Gan'arg Glaivesmith was played in the smoke games");
    }

    private static string Clean(string text) => System.Text.RegularExpressions.Regex.Replace(
        (text ?? "").Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
