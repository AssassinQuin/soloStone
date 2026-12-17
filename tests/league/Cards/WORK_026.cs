using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 失火（WORK_026，引擎文件 Sets/League/WORK_026.cs）：3 费法师稀有法术（火焰），「抽三张牌并将其点燃。
// 3回合后，摧毁其中仍在手中的牌。」
// 一张牌一组断言：卡表数值；抽三张各带燃烧记号（倒计时 3）、满手烧掉的两张不带；只有自己的回合结束递减
// （对手的回合终了不递减），点燃后第三个自己回合的结束销毁仍在手里的（直接进墓地）；先离手的提前熄灭、
// 不被「销毁」动到；末尾冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BurndownProof
{
    private const string Id = "WORK_026", Fire = "WORK_026e";

    [GroupProof("card-WORK_026")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Fire);
        Numbers();
        IgnitesTheThreeItDraws();
        BurnsOutAtTheThirdOwnTurnEnd();
        FullHandBurnsTwo();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.MAGE && card.Rarity == Rarity.RARE
            && card[GameTag.SPELL_SCHOOL] == 2,
            $"Burndown is a 3 mana rare Mage fire spell: {card.Cost} mana, class {card.Class}, school tag {card[GameTag.SPELL_SCHOOL]}");
        var fire = Cards.FromId(Fire);
        Check(fire.Type == CardType.ENCHANTMENT && fire.AssetId == 113338,
            $"the burn mark is the enchantment row WORK_026e: {fire.Type} dbf {fire.AssetId}");
    }

    // 燃烧记号与其倒计时；没带记号的牌读出 -1。
    private static int Countdown(IPlayable card)
    {
        var fire = card.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == Fire);
        return fire == null ? -1 : fire[GameTag.TAG_SCRIPT_DATA_NUM_1];
    }

    // 一号玩家手里只有失火、法力顶满，打出去；抽到的三张由 drawn 摆上牌库顶（PutOnTop 自底向上，
    // 倒着放让 drawn 的第一张先被抽到）。牌表本体用小精灵填充：开局发的三张挪去牌库底，不碍事。
    private static Controller CastBurndown(params string[] drawn)
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck("CS2_029"));
        var p = game.Player1;
        MechanicProof.SetHand(p, Id);
        LeagueCardsProof.PutOnTop(p, drawn.Reverse().ToArray());
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        return p;
    }

    // 抽进手里的三张各带燃烧记号，倒计时都是 3。
    private static void IgnitesTheThreeItDraws()
    {
        var p = CastBurndown("CS2_029", "CS2_023", "CS2_024");
        Check(MechanicProof.Hand(p).SequenceEqual(new[] { "CS2_029", "CS2_023", "CS2_024" }),
            $"the three drawn cards are in the hand: [{string.Join(", ", MechanicProof.Hand(p))}]");
        foreach (var card in p.HandZone)
            Check(Countdown(card) == 3, $"{card.Card.Id} is burning with a countdown of 3: {Countdown(card)}");
    }

    // 只有自己的回合结束递减；第三个自己回合的结束销毁仍在手里的三张（直接进墓地）。
    private static void BurnsOutAtTheThirdOwnTurnEnd()
    {
        var p = CastBurndown("CS2_029", "CS2_023", "CS2_024");
        var burning = p.HandZone.ToArray();
        Check(burning.Length == 3, $"three drawn cards are burning: {burning.Length}");

        MechanicProof.EndTurn(p);
        Check(burning.All(c => Countdown(c) == 2),
            $"the owner's turn end ticks the countdown to 2: {string.Join(", ", burning.Select(c => Countdown(c)))}");
        MechanicProof.EndTurn(p.Opponent);
        Check(burning.All(c => Countdown(c) == 2),
            $"the opponent's turn end does not tick: {string.Join(", ", burning.Select(c => Countdown(c)))}");
        MechanicProof.EndTurn(p);
        Check(burning.All(c => Countdown(c) == 1), $"the second own turn end ticks to 1: {string.Join(", ", burning.Select(c => Countdown(c)))}");
        MechanicProof.EndTurn(p.Opponent);
        MechanicProof.EndTurn(p);
        Check(burning.All(c => c.Zone == p.GraveyardZone && Countdown(c) == -1),
            "at the third own turn end the still-in-hand burning cards are destroyed straight to the graveyard");
    }

    // 满手打出：抽三张只进一张，后两张直接烧掉、不带记号；留下的那张照常在第三个自己回合的结束销毁，
    // 烧掉的两张不会被再动一次。
    private static void FullHandBurnsTwo()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck("CS2_029"));
        var p = game.Player1;
        MechanicProof.SetHand(p, "CS2_179", "CS2_200", "CS2_120", "CS2_093", "CS2_087", "CS2_171", "CS2_231", "CS2_168", "CS2_025", Id);
        LeagueCardsProof.PutOnTop(p, "CS2_024", "CS2_023", "CS2_029");
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        Check(p.HandZone.Count == 10, $"the hand filled back up: {p.HandZone.Count}");
        Check(p.HandZone.Count(c => Countdown(c) > 0) == 1 && Countdown(MechanicProof.InHand(p, "CS2_029")) == 3,
            "only the drawn-into-hand card is burning");
        var burnt = p.GraveyardZone.Where(c => c.Card.Id == "CS2_023" || c.Card.Id == "CS2_024").ToArray();
        Check(burnt.Length == 2 && burnt.All(c => Countdown(c) == -1),
            $"the two burnt draws are in the graveyard without the fire mark: [{string.Join(", ", burnt.Select(c => c.Card.Id))}]");

        MechanicProof.EndTurn(p);
        MechanicProof.EndTurn(p.Opponent);
        MechanicProof.EndTurn(p);
        MechanicProof.EndTurn(p.Opponent);
        MechanicProof.EndTurn(p);
        Check(p.GraveyardZone.FirstOrDefault(c => c.Card.Id == "CS2_029") != null,
            "the kept burning card is destroyed at the third own turn end");
        Check(burnt.All(c => c.Zone == p.GraveyardZone), "the burnt draws were not touched again");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("burndown", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Burndown was played in the smoke games");
        Console.WriteLine("  Burndown was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
