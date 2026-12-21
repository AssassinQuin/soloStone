using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 「牌库里没有相同的牌」的两个口径（Actions/DeckbuildingRules.cs）：起始牌库快照（StartedWithNoDuplicates，
// 看 Controller.DeckCards，开局后离开牌库的牌仍然算数）和打出时活牌库（HasNoDuplicates，看此刻 DeckZone，
// 被洗入、抽走的都改变答案）。两个口径判重的键都是卡牌身份（Card.Identity，同一张卡的重印算同一张）。
// 这里钉三件事：
// ①两个口径分叉：开局无重复的牌库，打牌途中洗进一张与既有牌同身份的牌——HasNoDuplicates 变 false、
//   StartedWithNoDuplicates 仍 true；再把那张抽走，HasNoDuplicates 回 true，起始快照从头到尾没动。
// ②身份键统一（原 Hunter.cs 的 Id 口径）：同一张卡的两个证件（雷诺杰克逊 LOE_011 和它的核心重印
//   CORE_LOE_011）同在牌库，按卡牌 Id 分组看不出重复、按身份判重——迷失者塞尔杜林（WW_815）的战吼
//   按身份判，什么都不做。战吼命中的那一面（无重复牌库免疫并攻击全部敌人）由 league-hunter 钉着。
// ③按身份分组的取样形态 DistinctByIdentity（发现类选项的共用分组，带 filter）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DeckUniquenessProof
{
    private const string Theldurin = "WW_815";       // 迷失者塞尔杜林：战吼「如果你的套牌里没有相同的牌」
    private const string Reno = "LOE_011";           // 雷诺杰克逊原版
    private const string RenoCore = "CORE_LOE_011";  // 雷诺杰克逊的核心重印：同一张卡的另一个证件

    // 开局无重复的 30 张（league-hunter 的无重复牌表，这里只为「起始牌库快照无重复」服务）。
    private static readonly string[] Distinct = {
        "CS2_168", "CS2_179", "CS2_121", "CS2_146", "CS2_182", "CS2_200", "CS2_171", "CS2_189",
        "EX1_531", "CS2_142", "CS2_131", "CS2_155", "CS2_161", "CS2_162", "CS2_187", "CS2_201",
        "CS2_033", "CS2_150", "CS2_147", "DS1_055", "CS2_042", "CS2_024", "CS2_029", "CS2_105",
        "CS2_077", "CS2_008", "AT_004", "EX1_582", "GVG_096", "CS2_106" };

    [GroupProof("deck-uniqueness")]
    internal static void Run()
    {
        TheTwoGaugesDiverge();
        ReprintsAreDuplicatesAndTheldurinStaysSilent();
    }

    // ①+③：活牌库口径跟着洗入/抽走变，起始快照口径不动；DistinctByIdentity 按身份分组、filter 先于分组生效。
    private static void TheTwoGaugesDiverge()
    {
        var game = MechanicProof.NewGame(Distinct.Select(Cards.FromId).ToList(), MechanicProof.Deck());
        var player = game.Player1;
        // 开局发走的手牌原样放回牌库（换进一张牌库外的手牌）：此刻牌库恰好是起始牌库的全部实体。
        MechanicProof.SetHand(player, MechanicProof.Wisp);
        int fullDeck = player.DeckZone.Count;
        Check(fullDeck == 30, $"the opening hand was returned so the deck holds its starting cards: {fullDeck}");
        Check(DeckbuildingRules.HasNoDuplicates(player), "the live deck of a duplicate-free starting deck has no duplicates");
        Check(DeckbuildingRules.StartedWithNoDuplicates(player), "the starting deck has no duplicates");
        Check(DeckbuildingRules.DistinctByIdentity(player).Count == fullDeck, "each card of the duplicate-free deck is its own identity group");
        Check(DeckbuildingRules.DistinctByIdentity(player, p => false).Count == 0, "the filter is applied before grouping");

        // 洗进一张与既有牌同身份的牌（照 LeagueCardsProof.PutOnTop 的写法，留下实体好抽走）：
        // 活牌库口径变 false，起始快照口径仍 true——这就是两个口径的分叉。
        var extra = Entity.FromCard(player, Cards.FromId(Distinct[0]),
            new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
        Check(!DeckbuildingRules.HasNoDuplicates(player), "after the shuffle-in the live deck holds a duplicate");
        Check(DeckbuildingRules.StartedWithNoDuplicates(player), "the starting-deck gauge does not see a mid-game shuffle-in");

        // 再把那张抽走：活牌库口径回 true；起始快照口径从头到尾没动过。
        Generic.DrawFromDeck(player, extra);
        Check(extra.Zone == player.HandZone, "the shuffled-in card left the deck");
        Check(DeckbuildingRules.HasNoDuplicates(player), "after drawing it out the live deck has no duplicates again");
        Check(DeckbuildingRules.DistinctByIdentity(player).Count == fullDeck, "the identity groups are back to one per card");
        Check(DeckbuildingRules.StartedWithNoDuplicates(player), "the starting-deck gauge is still the same snapshot");
    }

    // ②：同一张卡的两个证件（雷诺原版和核心重印）同在牌库：按 Id 看不出重复、按身份判重；
    // 迷失者塞尔杜林按身份判，战吼什么都不做。
    private static void ReprintsAreDuplicatesAndTheldurinStaysSilent()
    {
        Check(Cards.FromId(Reno).IsSameCardAs(Cards.FromId(RenoCore))
            && Cards.FromId(Reno).Id != Cards.FromId(RenoCore).Id,
            "Reno Jackson and its Core reprint share an identity and differ in Id");
        MechanicProof.Registered(Theldurin);
        var deckIds = Distinct.Skip(2).Concat(new[] { Reno, RenoCore });
        var game = MechanicProof.NewGame(deckIds.Select(Cards.FromId).ToList(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Theldurin);
        Check(player.DeckZone.Count == 30, "the pair deck holds its 30 starting cards");
        Check(player.DeckZone.GroupBy(p => p.Card.Id).All(g => g.Count() == 1),
            "by card Id the pair deck holds no duplicates");
        Check(!DeckbuildingRules.HasNoDuplicates(player), "by card identity the reprint pair is a duplicate");
        var groups = DeckbuildingRules.DistinctByIdentity(player);
        Check(groups.Count == 29 && groups.Count(g => g.Count == 2) == 1,
            $"the distinct groups fold the two printings into one group: {groups.Count} groups, "
            + groups.Count(g => g.Count == 2) + " of size 2");

        LeagueCardsProof.Summon(game.Player2, "CS2_146");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Theldurin));
        var body = player.BoardZone.OfType<Minion>().First(m => m.Card.Id == Theldurin);
        Check(body[GameTag.IMMUNE] == 0 && game.Player2.Hero.Damage == 0
            && game.Player2.BoardZone.All(m => !m.IsDead),
            "a deck whose only duplicate is the reprint pair leaves the battlecry without an effect");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
