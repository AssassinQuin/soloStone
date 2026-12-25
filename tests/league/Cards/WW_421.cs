using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 帮派头领普德（WW_421，引擎文件 Sets/League/WW_421.cs）的逐卡证明：卡表数值、卡面文本、
// 可复活名单（wiki article_notes 的裁定）、复活+风怒的每个行为面（满场停、剩一格停、敌方死亡不算），
// 末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class KingpinPudProof
{
    private const string Id = "WW_421";
    private const string Boulderfist = "CS2_200";   // 6 费 6/7，无种族——wiki 点名的彩蛋复活对象

    [GroupProof("card-WW_421")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        EligibleListPinned();
        ResurrectsDeadBoulderfistWithWindfury();
        ResurrectsEveryEligibleDeath();
        NonGangDeathsStayDead();
        EnemyDeathsDoNotCount();
        StopsAtFullBoard();
        StopsWhenOneSlotLeft();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 7
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Kingpin Pud is a 6 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral battlecry legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Clean(card.Text).Contains("Battlecry: Resurrect your Ogre-Gang. Give them Windfury."), $"its text: {Clean(card.Text)}");
    }

    // 「食人魔帮众」按卡判不按种族判（wiki article_notes：三张 Ogre-Gang + 石拳食人魔彩蛋）。
    // 石拳食人魔本身无种族（tag 200 缺席）——种族过滤复活不了它，名单必须钉这四张 dbf。
    private static void EligibleListPinned()
    {
        Check(Cards.FromId(Boulderfist).GetRawRace() != Race.OGRE, "Boulderfist Ogre has no race; the resurrect filter must be card-based");
        Check(KingpinPud.GangDbfIds.OrderBy(d => d).SequenceEqual(new[] { 101549, 101550, 101551, 1686 }.OrderBy(d => d)),
            "the resurrectable list is the three Ogre-Gang cards plus Boulderfist Ogre: " + string.Join(",", KingpinPud.GangDbfIds));
    }

    private static void ResurrectsDeadBoulderfistWithWindfury()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var dead = LeagueCardsProof.Summon(player, Boulderfist);
        MechanicProof.Damage(game, dead, 99);
        Check(dead.Zone.Type == Zone.GRAVEYARD, "the Boulderfist died");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var revived = player.BoardZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == Boulderfist);
        Check(revived != null, "the Boulderfist came back");
        Check(revived.Id != dead.Id, "the revived body is a new entity");
        Check(revived.AttackDamage == 6 && revived.Health == 7, $"it is a fresh 6/7: {revived.AttackDamage}/{revived.Health}");
        Check(revived[GameTag.WINDFURY] == 1, "the revived Boulderfist has Windfury");
        Check(player.BoardZone.Count == 2, $"the board holds Pud and the Boulderfist only: {player.BoardZone.Count}");
    }

    // 同一张帮众死两次是两个候选，全部复活，每个都有风怒。
    private static void ResurrectsEveryEligibleDeath()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var first = LeagueCardsProof.Summon(player, Boulderfist);
        MechanicProof.Damage(game, first, 99);
        var second = LeagueCardsProof.Summon(player, Boulderfist);
        MechanicProof.Damage(game, second, 99);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var revived = player.BoardZone.OfType<Minion>().Where(m => m.Card.Id == Boulderfist).ToArray();
        Check(revived.Length == 2, $"both deaths came back: {revived.Length}");
        Check(revived.All(m => m[GameTag.WINDFURY] == 1), "every revived minion has Windfury");
    }

    // 帮众名单以外的死亡不复活（无种族的小精灵）。
    private static void NonGangDeathsStayDead()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Damage(game, wisp, 99);
        Check(wisp.Zone.Type == Zone.GRAVEYARD, "the wisp died");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1, $"nothing was resurrected, Pud alone: {player.BoardZone.Count}");
    }

    // 对手的死亡不算「你的食人魔帮众」。
    private static void EnemyDeathsDoNotCount()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var dead = LeagueCardsProof.Summon(foe, Boulderfist);
        MechanicProof.Damage(game, dead, 99);
        Check(dead.Zone.Type == Zone.GRAVEYARD, "the enemy Boulderfist died");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1, $"the enemy body stays dead, Pud alone: {player.BoardZone.Count}");
    }

    // 战场满了整个复活停手：七格都在，两个死亡的帮众留在墓地，不抛异常。
    private static void StopsAtFullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var first = LeagueCardsProof.Summon(player, Boulderfist);
        MechanicProof.Damage(game, first, 99);
        var second = LeagueCardsProof.Summon(player, Boulderfist);
        MechanicProof.Damage(game, second, 99);
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        Check(player.BoardZone.Count == 6, $"six minions up: {player.BoardZone.Count}");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 7, $"the board is full with Pud: {player.BoardZone.Count}");
        Check(!player.BoardZone.OfType<Minion>().Any(m => m.Card.Id == Boulderfist), "no gang minion was resurrected into a full board");
    }

    // 剩一格时复活一个就停：第二个候选留在墓地，也没有风怒可给。
    private static void StopsWhenOneSlotLeft()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var first = LeagueCardsProof.Summon(player, Boulderfist);
        MechanicProof.Damage(game, first, 99);
        var second = LeagueCardsProof.Summon(player, Boulderfist);
        MechanicProof.Damage(game, second, 99);
        for (int i = 0; i < 5; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        Check(player.BoardZone.Count == 5, $"five minions up: {player.BoardZone.Count}");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var revived = player.BoardZone.OfType<Minion>().Where(m => m.Card.Id == Boulderfist).ToArray();
        Check(player.BoardZone.Count == 7, $"one resurrect filled the last slot: {player.BoardZone.Count}");
        Check(revived.Length == 1 && revived[0][GameTag.WINDFURY] == 1, "exactly one came back, with Windfury");
        Check(player.GraveyardZone.OfType<Minion>().Count(m => m.Card.Id == Boulderfist) == 2,
            "both dead bodies stayed in the graveyard (a resurrect summons a new entity)");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("kingpin-pud-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Kingpin Pud was played in the smoke games");
    }

    private static string Clean(string text) => System.Text.RegularExpressions.Regex.Replace(
        (text ?? "").Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
