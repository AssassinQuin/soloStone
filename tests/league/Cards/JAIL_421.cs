// 突牙（JAIL_421）的逐卡证明：基础集卡（Sets/ESCAPEFROM_VIOLET_HOLD/Warptooth.cs 以 [StandardCard] 登记，
// SwapRules.DeclareDamageSummon(card, 4) 挂的伤召触发），这里只写证明不建 League 卡文件。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class WarptoothProof
{
    private const string Id = "JAIL_421";
    private const int DbfId = 125803;

    [GroupProof("card-JAIL_421")]
    internal static void Run()
    {
        RegisteredAsBaseSetCard();
        Numbers();
        FourDistinctVictimsSummonTheHandCopy();
        FourDistinctVictimsSummonTheDeckCopy();
        ThreeVictimsStayPut();
        OnlyYourOwnTurnCounts();
        Smoke();
    }

    // 基础集登记方式与 League 卡不同：认 Implemented 和 dbfId 模块，LeagueVersions 里没有它。
    private static void RegisteredAsBaseSetCard()
    {
        Check(Cards.FromId(Id).Implemented, "Warptooth has a behaviour");
        Check(EffectModules.ByDbfId.ContainsKey(DbfId), $"Warptooth is registered under dbfId {DbfId}");
        Check(EffectModules.LeagueVersions.Count(e => e.Id == Id) == 0,
            "Warptooth is a base-set card and is not in the league versions list");
    }

    // 卡面数值按基础卡表行（facts/violet-hold-2026-09.json 的 JAIL_421 行）钉住。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.LEGENDARY && card.IsRace(Race.BEAST),
            $"Warptooth is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} warrior legendary Beast: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.CHARGE] == 1, $"the row carries Charge: {card[GameTag.CHARGE]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("__", " ").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Charge. If four friendly characters take damage on one of your turns, summon this from hand or deck."),
            $"its text: {text}");
    }

    // 手牌里的那一只：己方回合四个不同角色受伤（英雄加三只 1/1），战吼之前它自己跳上场，带冲锋能立刻打。
    private static void FourDistinctVictimsSummonTheHandCopy()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        var wisps = new[] { LeagueCardsProof.Summon(player, MechanicProof.Wisp),
            LeagueCardsProof.Summon(player, MechanicProof.Wisp), LeagueCardsProof.Summon(player, MechanicProof.Wisp) };
        MechanicProof.Damage(game, player.Hero, 1);
        foreach (var wisp in wisps) MechanicProof.Damage(game, wisp, 1);
        var teeth = player.BoardZone.Where(m => m.Card.Id == Id).ToArray();
        Check(teeth.Length == 1 && !player.HandZone.Any(c => c.Card.Id == Id)
            && player.DeckZone.Count(m => m.Card.Id == Id) == 0,
            $"the hand copy jumped onto the board: {Board(player)}, hand {player.HandZone.Count}");
        Check(teeth.All(t => t[GameTag.CHARGE] == 1), $"the summoned Warptooth keeps Charge: {teeth.Sum(t => t[GameTag.CHARGE])}");
        if (teeth.Length == 1)
            Check(MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, teeth[0], foe.Hero) != null,
                "the charged Warptooth may attack right away");
    }

    // 牌库里的那一只：手上没有它时，触发把牌库里的拖上场。
    private static void FourDistinctVictimsSummonTheDeckCopy()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Id), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player);
        int copiesInDeck = player.DeckZone.Count(m => m.Card.Id == Id);
        var wisps = new[] { LeagueCardsProof.Summon(player, MechanicProof.Wisp),
            LeagueCardsProof.Summon(player, MechanicProof.Wisp), LeagueCardsProof.Summon(player, MechanicProof.Wisp) };
        MechanicProof.Damage(game, player.Hero, 1);
        foreach (var wisp in wisps) MechanicProof.Damage(game, wisp, 1);
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == copiesInDeck
            && player.DeckZone.Count(m => m.Card.Id == Id) == 0,
            $"the deck copy(es) answered the trigger: {copiesInDeck} in deck before, {Board(player)} after");
    }

    // 只有三个受害者：差一个，手牌里的突牙不动。
    private static void ThreeVictimsStayPut()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        var wisps = new[] { LeagueCardsProof.Summon(player, MechanicProof.Wisp),
            LeagueCardsProof.Summon(player, MechanicProof.Wisp), LeagueCardsProof.Summon(player, MechanicProof.Wisp) };
        foreach (var wisp in wisps) MechanicProof.Damage(game, wisp, 1);
        Check(player.HandZone.Any(c => c.Card.Id == Id) && player.BoardZone.Count(m => m.Card.Id == Id) == 0,
            $"three victims summon nothing: hand still holds Warptooth, board {Board(player)}");
    }

    // 对手的回合不算数：四个受害者全落在对方回合什么也不发生，回到自己的回合重新数。
    private static void OnlyYourOwnTurnCounts()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        var first = new[] { LeagueCardsProof.Summon(player, MechanicProof.Wisp),
            LeagueCardsProof.Summon(player, MechanicProof.Wisp), LeagueCardsProof.Summon(player, MechanicProof.Wisp) };
        MechanicProof.EndTurn(player);
        MechanicProof.Damage(game, player.Hero, 1);
        foreach (var wisp in first) MechanicProof.Damage(game, wisp, 1);
        Check(player.HandZone.Any(c => c.Card.Id == Id) && player.BoardZone.Count(m => m.Card.Id == Id) == 0,
            $"four victims on the foe's turn do nothing: hand {player.HandZone.Count}, board {Board(player)}");
        MechanicProof.EndTurn(game.Player2);
        var second = new[] { LeagueCardsProof.Summon(player, MechanicProof.Wisp),
            LeagueCardsProof.Summon(player, MechanicProof.Wisp), LeagueCardsProof.Summon(player, MechanicProof.Wisp) };
        MechanicProof.Damage(game, player.Hero, 1);
        foreach (var wisp in second) MechanicProof.Damage(game, wisp, 1);
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1 && !player.HandZone.Any(c => c.Card.Id == Id),
            $"the fresh turn counts its own four victims: {Board(player)}, hand {player.HandZone.Count}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("warptooth", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "the greedy mirror played Warptooth");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
