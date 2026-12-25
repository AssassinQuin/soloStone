using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 鼠王（SW_323，引擎文件 Sets/League/SW_323.cs）的逐卡证明：卡表数值、卡面文本、亡语/突袭在卡表、
// 卡上不挂 card.Dormant（进场即睡是本卡的错误读法）、SW_323e 行在表；打出后醒着、死了按死时定义
// 复召出睡着的新本体（计数从 0 起）；计数只数进休眠后的友方死亡（进场前死的不算、己方那次不算、
// 对面的不算）、数满 5 自己醒来清掉不可触碰；被自己的死腾出的格子装得下复活的本体；末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TheRatKingProof
{
    private const string Id = "SW_323";
    private const string Slumber = "SW_323e";
    private const string Ogre = "CS2_200";      // 6/7：鼠王打不死它，反击 6 点打死 5/5 的鼠王

    [GroupProof("card-SW_323")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Slumber);
        Numbers();
        SlumbersOnDeathThenRevivesAfterFiveDeaths();
        DeathsBeforeSlumberDoNotCount();
        RevivesIntoTheFreedSlot();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.HUNTER && card.Rarity == Rarity.LEGENDARY,
            $"The Rat King is a 5 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} hunter legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.DEATHRATTLE] == 1,
            "the table row carries Rush and Deathrattle");
        Check(card.Dormant == null,
            "the card carries no Dormant definition: it only sleeps when its deathrattle fires, never on entry");
        var enchant = Cards.FromId(Slumber);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.AssetId == 64982,
            $"the slumber enchantment is an exported enchantment card: {enchant.Type}, dbf {enchant.AssetId}");
        Check(TheRatKing.SlumberDeathsNeeded == 5, "the slumber counts five friendly deaths");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Rush. Deathrattle: Go Dormant. Revive after 5 friendly minions die."), $"its text: {text}");
    }

    // 打出醒着（rush 当回合就能打）、撞 6/7 死掉、亡语复召出睡着的新本体、然后只数之后的友方死亡：
    // 4 只睡着（第 4 只时计数 4）、对面的两只死亡不推进计数、第 5 只友方死亡当场醒来。
    private static void SlumbersOnDeathThenRevivesAfterFiveDeaths()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var king = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(!king.IsDormant && !DormantRules.HasState(king),
            "a freshly played Rat King is awake, not dormant");
        var attack = MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, king, ogre);
        Check(attack != null, "the Rush attack on the Ogre is offered");
        Check(game.Process(attack), "the Rush attack is accepted");
        Check(king.Zone.Type == Zone.GRAVEYARD, "the 6 damage retaliation killed the Rat King");

        var body = player.BoardZone.OfType<Minion>().Single(m => m.Card.Id == Id);
        Check(body.Id != king.Id, "the slumbering body is a fresh entity");
        Check(body.IsDormant && DormantRules.HasState(body) && body[GameTag.UNTOUCHABLE] == 1,
            "the revived Rat King went dormant (untouchable while asleep)");
        Check(body.AttackDamage == 5 && body.Health == 5, $"it revived at its base 5/5: {body.AttackDamage}/{body.Health}");
        Check(body.AppliedEnchantments?.Any(a => a.Card.Id == Slumber) == true,
            "the slumber enchantment holds the death counter");
        Check(body[TheRatKing.SlumberDeaths] == 0,
            "the king's own death is not counted: the counter starts at 0 once asleep");

        KillFriendlyWisp(game, player);
        KillFriendlyWisp(game, player);
        Check(body[TheRatKing.SlumberDeaths] == 2 && body.IsDormant, "two friendly deaths later it still sleeps");
        var enemyWisp = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.Damage(game, enemyWisp, 99);
        var enemyWisp2 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.Damage(game, enemyWisp2, 99);
        Check(body[TheRatKing.SlumberDeaths] == 2 && body.IsDormant,
            "enemy deaths do not advance the slumber counter");
        KillFriendlyWisp(game, player);
        KillFriendlyWisp(game, player);
        Check(body[TheRatKing.SlumberDeaths] == 4 && body.IsDormant,
            "four friendly deaths is one short: still asleep");
        KillFriendlyWisp(game, player);
        Check(!body.IsDormant && body[GameTag.UNTOUCHABLE] == 0,
            "the fifth friendly death revived the Rat King");
    }

    // 进休眠之前的友方死亡不算：先死 3 只再让鼠王死，计数仍从 0 起，之后要再死满 5 只才醒。
    private static void DeathsBeforeSlumberDoNotCount()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var king = player.BoardZone.Single(m => m.Card.Id == Id);
        KillFriendlyWisp(game, player);
        KillFriendlyWisp(game, player);
        KillFriendlyWisp(game, player);
        Check(!king.IsDormant, "three friendly deaths while the king is alive do not put it to sleep");
        var attack = MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, king, ogre);
        Check(game.Process(attack), "the Rush attack is accepted");
        var body = player.BoardZone.OfType<Minion>().Single(m => m.Card.Id == Id);
        Check(body.IsDormant && body[TheRatKing.SlumberDeaths] == 0,
            "the slumber counter starts fresh at 0, not at the 3 earlier deaths");
        for (int i = 0; i < 4; i++)
        {
            KillFriendlyWisp(game, player);
            Check(body.IsDormant, $"after {i + 1} deaths since the slumber began it is still asleep");
        }
        KillFriendlyWisp(game, player);
        Check(!body.IsDormant, "the fifth death counted from the slumber revived it");
    }

    // 七格满员时鼠王死了：自己的死腾出的一格装下复活的本体（6 只小精灵 + 睡着的鼠王 = 7）。
    private static void RevivesIntoTheFreedSlot()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var king = player.BoardZone.Single(m => m.Card.Id == Id);
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        Check(player.BoardZone.Count == 7, $"the board is full with the king and six wisps: {player.BoardZone.Count}");
        var attack = MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, king, ogre);
        Check(game.Process(attack), "the Rush attack is accepted");
        Check(player.BoardZone.Count == 7, $"the revived body took the slot its own death freed: {player.BoardZone.Count}");
        Check(player.BoardZone.OfType<Minion>().Count(m => m.Card.Id == Id) == 1, "exactly one Rat King is on the board");
        Check(player.BoardZone.OfType<Minion>().Single(m => m.Card.Id == Id).IsDormant, "the revived king is dormant");
    }

    private static void KillFriendlyWisp(Game game, Controller player)
    {
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Damage(game, wisp, 99);
        Check(wisp.Zone.Type == Zone.GRAVEYARD, "the friendly wisp died");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("the-rat-king", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "The Rat King was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
