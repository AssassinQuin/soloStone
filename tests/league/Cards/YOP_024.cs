using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 灵魂指引（YOP_024，引擎文件 Sets/League/YOP_024.cs）：1 费法术，「检视两张法术牌。将其中一张置入你的
// 手牌；或者过载：（1），获取这两张牌。」
// 一张牌一组断言：有行为、卡表数值（卡表过载标签在、出牌路径的自动过载已关）、检视的三选项（两张不同的
// 法术 + 衍生牌灵力之路 YOP_024t）、选一张只有它进手且不过载、选「灵力之路」两张都进手且过载（1）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GuidanceProof
{
    private const string Id = "YOP_024", SpiritPathId = "YOP_024t";

    [GroupProof("card-YOP_024")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, SpiritPathId);
        Numbers();
        TakingOneSpellAddsOnlyIt();
        TakingBothOverloadsAndAddsBoth();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Rarity == Rarity.RARE,
            $"Guidance is a 1 mana rare spell: {card.Cost} mana");
        Check(card[GameTag.OVERLOAD] == 1 && !card.HasOverload,
            $"the row carries Overload (1) but the play path does not auto-overload: tag {card[GameTag.OVERLOAD]}, auto {card.HasOverload}");
        var path = Cards.FromId(SpiritPathId);
        Check(path.Type == CardType.SPELL && path.Cost == 0 && !path.HasOverload,
            $"Spirit Path is the 0-cost spell option: cost {path.Cost}, its text carries the Overload, the row no overload tag");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Look at two spells.") && text.Contains("Overload:") && text.Contains("get both"),
            $"its text: {text}");
    }

    // 选一张：只有选中的法术进手，不过载。
    private static void TakingOneSpellAddsOnlyIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));

        var offers = Offers(game, player);
        Check(offers.Count == 3, $"the look shows two spells plus the Spirit Path option: {offers.Count} options");
        var spells = offers.Where(o => o.Card.Id != Id && o.Card.Id != SpiritPathId).ToArray();
        Check(spells.Length == 2 && spells.All(o => o.Card.Type == CardType.SPELL)
            && spells.Select(o => o.Card.Id).Distinct().Count() == spells.Length,
            $"the two offers are distinct spells: {string.Join(", ", spells.Select(o => o.Card.Id))}");
        Check(offers.Any(o => o.Card.Id == SpiritPathId), "the third option is the Spirit Path spell, not the Guidance card itself");

        var picked = MechanicProof.Answer(game, player, o => o.Card.Id != Id && o.Card.Id != SpiritPathId);
        Check(picked.Zone == player.HandZone && picked.Card.Type == CardType.SPELL,
            $"the picked spell went to the hand: {picked.Card.Id}");
        Check(player.HandZone.Count == 1, $"only the picked spell entered the hand: {player.HandZone.Count} card");
        Check(player.OverloadOwed == 0, $"taking one spell does not overload: owed {player.OverloadOwed}");
    }

    // 选「灵力之路」（= 过载（1）获取两张）：两张都进手，过载欠 1。
    private static void TakingBothOverloadsAndAddsBoth()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));

        var offers = Offers(game, player);
        var spellIds = offers.Where(o => o.Card.Id != Id && o.Card.Id != SpiritPathId).Select(o => o.Card.Id).ToArray();
        var picked = MechanicProof.Answer(game, player, o => o.Card.Id == SpiritPathId);
        Check(picked.Card.Id == SpiritPathId, "the take-both option is the Spirit Path spell");
        Check(player.HandZone.Count == 2 && player.HandZone.Select(c => c.Card.Id).OrderBy(x => x).SequenceEqual(spellIds.OrderBy(x => x)),
            $"both spells entered the hand: {string.Join(", ", player.HandZone.Select(c => c.Card.Id))}");
        Check(player.OverloadOwed == 1, $"taking both overloads (1): owed {player.OverloadOwed}");
    }

    private static System.Collections.Generic.IReadOnlyList<IPlayable> Offers(Game game, Controller player) =>
        game.GetPendingDecisions().First(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)
            .Options.Select(o => (IPlayable)game.IdEntityDic[o.EntityId]).ToArray();

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("guidance", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Guidance was played in the smoke games");
        Console.WriteLine("  Guidance was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
