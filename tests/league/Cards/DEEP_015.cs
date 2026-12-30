// 义肢假手（DEEP_015，引擎文件 Sets/League/DEEP_015.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class ProstheticHandProof
{
    private const string Id = "DEEP_015";

    [GroupProof("card-DEEP_015")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        MergesIntoTheRightMech();
        StaysSeparateBesideNonMech();
        RebornOnce();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 1
            && card.Class == CardClass.DEATHKNIGHT && card.Rarity == Rarity.RARE,
            $"Prosthetic Hand is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} deathknight rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Magnetic, Reborn Can Magnetize to Mechs or Undead."), $"its text: {text}");
        Check(card[GameTag.MODULAR] == 1 && card[GameTag.REBORN] == 1,
            $"the row carries Magnetic and Reborn: MODULAR {card[GameTag.MODULAR]}, REBORN {card[GameTag.REBORN]}");
    }

    // 左边是机械：打出即融合进右邻的机械，本体消失，属性叠上去。
    private static void MergesIntoTheRightMech()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "GVG_044");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.IsRace(Race.MECHANICAL),
            $"a Mech stands on the board: {Board(player)}");
        int attackBefore = player.BoardZone[0].AttackDamage;
        int healthBefore = player.BoardZone[0].Health;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1
            && player.BoardZone[0].AttackDamage == attackBefore + 3 && player.BoardZone[0].Health == healthBefore + 1,
            $"merged into the Mech: {attackBefore}/{healthBefore} -> {player.BoardZone[0].AttackDamage}/{player.BoardZone[0].Health}");
    }

    // 左边不是机械：按普通随从落场，不融合。
    private static void StaysSeparateBesideNonMech()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 2 && player.BoardZone[0].Card.Id == Id
            && player.BoardZone[0].AttackDamage == 3 && player.BoardZone[0].Health == 1,
            $"played as a separate 3/1 next to a non-Mech: {Board(player)}");
    }

    // 复生：被打死以后以 1 点生命爬回来一次，再死就真的死。
    private static void RebornOnce()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var summoned = LeagueCardsProof.Summon(player, Id);
        Check(summoned[GameTag.REBORN] == 1, $"the summoned Hand carries Reborn: {summoned[GameTag.REBORN]}");
        MechanicProof.Damage(game, summoned, 3);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id
            && player.BoardZone[0].Health == 1 && player.BoardZone[0].AttackDamage == 3,
            $"it crawls back at 1 Health with full attack: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 1);
        Check(player.BoardZone.Count == 0, $"no second reborn: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("prosthetic-hand", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "the greedy mirror played Prosthetic Hand");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
