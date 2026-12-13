using System;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 游侠斥候（GDB_841，引擎文件 Sets/League/GDB_841.cs）：1 费 1/2 猎人普通随从（德莱尼），
// 卡表文本「在你发现一张牌后，获取一张它的复制。」机制的场景（事件本身、非发现的选择、对面的发现、
// 选中减费的宝库闯入者）在 AfterDiscoverProof；这里一张牌一组断言：卡表数值、发现完成给复制的直接场景
// （普通发现、战吼里选两次的发现各给一张、选完直接上战场的也给一张进手、对面的发现不给、手牌满烧掉、
// 被发现召出来时不复制自己——补丁 31.6.0）、冒烟。发现供选的牌每场摆成固定的三张，池子不参与。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RangariScoutProof
{
    private const string Id = "GDB_841", Tavish = "AV_113";
    private const string Wisp = MechanicProof.Wisp;
    private const string Boar = MechanicProof.Boar;
    private const string Raptor = MechanicProof.Raptor;
    private const string Grunt = MechanicProof.Taunt;

    [GroupProof("card-GDB_841")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        APlainDiscoverGetsACopy();
        ADiscoverInsideABattlecryGivesACopyForEachPick();
        ASummonDiscoverStillGivesAHandCopy();
        TheOpponentsDiscoverGivesNothing();
        AFullHandBurnsTheCopy();
        SummonedByADiscoverItselfGivesNoSelfCopy();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 1 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.HUNTER && card.Rarity == Rarity.COMMON
            && card[GameTag.CARDRACE] == (int)Race.DRAENEI && card[GameTag.TRIGGER_VISUAL] == 1,
            $"Rangari Scout is a 1 mana 1/2 Hunter common Draenei: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, "
            + $"class {card.Class}, rarity {card.Rarity}, race {card[GameTag.CARDRACE]}");
        string text = Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text == "After you <b>Discover</b> a card, get a copy of it.", $"its text: {text}");
    }

    // 场上的斥候在，普通发现（选完进手）答完：手里是选中的那张加一张它的复制，复制是另起的实体，
    // 显眼的来源（DISPLAYED_CREATOR）是斥候。
    private static void APlainDiscoverGetsACopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var scout = LeagueCardsProof.Summon(player, Id);
        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.HAND, Boar, Raptor, Grunt);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        var boars = player.HandZone.Where(c => c.Card.Id == Boar).ToList();
        Check(boars.Count == 2, $"the hand holds the picked card and a copy: hand [{string.Join(", ", MechanicProof.Hand(player))}]");
        var copy = boars.First(c => c.Id != picked.Id);
        Check(copy[GameTag.DISPLAYED_CREATOR] == scout.Id, $"the copy's displayed creator is the Scout: {copy[GameTag.DISPLAYED_CREATOR]} vs {scout.Id}");
    }

    // 战吼里的发现、选两次的各给一张（Beaststalker Tavish 的两段强化奥秘，Wiki 页面的例子）：两张奥秘都施放进奥秘区，
    // 手里各多一张同样的奥秘；复制自己不再触发（每张恰好一份）。
    private static void ADiscoverInsideABattlecryGivesACopyForEachPick()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Tavish);
        MechanicProof.Mana(player, 10);
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Tavish));
        var first = MechanicProof.Answer(game, player);
        var second = MechanicProof.Answer(game, player);
        Check(first.Card.Id != second.Card.Id, $"two discovers picked two different secrets: {first.Card.Id}, {second.Card.Id}");
        var secrets = player.SecretZone.Select(z => z.Card.Id).ToList();
        Check(secrets.Contains(first.Card.Id) && secrets.Contains(second.Card.Id) && secrets.Count == 2,
            $"both picks were cast into the Secret zone: [{string.Join(", ", secrets)}]");
        var hand = MechanicProof.Hand(player);
        Check(hand.Count(id => id == first.Card.Id) == 1 && hand.Count(id => id == second.Card.Id) == 1,
            $"a copy of each pick is in hand, once each: [{string.Join(", ", hand)}]");
    }

    // 选完直接上战场的发现（ChoiceAction.SUMMON）也给一张进手：选中上了战场，手里多一张它的复制。
    private static void ASummonDiscoverStillGivesAHandCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player);
        LeagueCardsProof.Summon(player, Id);
        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.SUMMON, Boar, Raptor, Grunt);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Grunt);
        Check(picked.Zone == player.BoardZone, $"the pick was summoned to the board: {picked.Zone?.Type}");
        Check(MechanicProof.Hand(player).Count(id => id == Grunt) == 1,
            $"a copy of the summoned pick is in hand: [{string.Join(", ", MechanicProof.Hand(player))}]");
    }

    // 对面的发现不给：对面场上的斥候在我发现时不动作（卡面是「你」发现）。
    private static void TheOpponentsDiscoverGivesNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.SetHand(game, player);
        LeagueCardsProof.SetHand(game, foe);
        LeagueCardsProof.Summon(foe, Id);
        OpenDiscover(game, player, player.Hero, ChoiceAction.HAND, Boar, Raptor, Grunt);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        Check(foe.HandZone.Count == 0, $"the opponent's Scout gave its controller nothing: their hand holds [{string.Join(", ", MechanicProof.Hand(foe))}]");
        Check(MechanicProof.Hand(player).Count(id => id == Boar) == 1,
            "my pick lands in my hand as usual: " + string.Join(", ", MechanicProof.Hand(player)));
    }

    // 手牌满：复制烧掉，选中的那张照原路也烧掉（Discover 页 Notes：结算段末尾进手，这一段里手牌满了就弃掉），
    // 手牌不变。
    private static void AFullHandBurnsTheCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Enumerable.Repeat(Wisp, 10).ToArray());
        LeagueCardsProof.Summon(player, Id);
        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.HAND, Boar, Raptor, Grunt);
        MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        Check(player.HandZone.Count == 10, $"the full hand stays full: {player.HandZone.Count}");
        Check(player.GraveyardZone.Count(c => c.Card.Id == Boar) == 2,
            $"both the copy and the picked card were burnt: {player.GraveyardZone.Count(c => c.Card.Id == Boar)} Boars in the graveyard");
    }

    // 补丁 31.6.0：斥候自己是被这个发现召出来的（选中的就是它自己），不给自己复制；
    // 随后的发现照常给（它已经在场上了）。
    private static void SummonedByADiscoverItselfGivesNoSelfCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player);
        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.SUMMON, Id, Boar, Raptor);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Id);
        Check(picked.Zone == player.BoardZone && picked.Card.Id == Id, $"the Scout was summoned by the Discover: {picked.Zone?.Type}");
        Check(picked.ActivatedTrigger != null, "the summoned Scout carries its trigger from entering the board");
        Check(!MechanicProof.Hand(player).Any(c => c == Id) && player.GraveyardZone.Count(c => c.Card.Id == Id) == 0,
            "no copy of itself went to the hand: hand [" + string.Join(", ", MechanicProof.Hand(player)) + "]");

        OpenDiscover(game, player, source, ChoiceAction.HAND, Boar, Raptor, Grunt);
        MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        Check(MechanicProof.Hand(player).Count(id => id == Boar) == 2,
            "a later Discover gets the picked card and its copy: [" + string.Join(", ", MechanicProof.Hand(player)) + "]");
    }

    // 开一个发现：供选的三张摆成固定的，action 是发现选完的交付方式（CreateChoiceCards 就是 DiscoverTask 开选择走的引擎路径）。
    private static void OpenDiscover(Game game, Controller player, IEntity source, ChoiceAction action, params string[] offers)
    {
        Check(Generic.CreateChoiceCards.Invoke(player, source, null, ChoiceType.GENERAL, action,
                offers.Select(Cards.FromId).ToArray(), null),
            "the discover opened with " + string.Join(", ", offers));
        Console.WriteLine("  offers: " + string.Join(", ", player.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id)));
        game.Facts.MarkDiscover(player);
    }

    private static void Smoke()
    {
        // 冒烟：斥候加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完；斥候被打了出来。
        var run = MechanicProof.Smoke("rangari-scout", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Rangari Scout was played in the smoke games");
        Console.WriteLine("  Rangari Scout was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
