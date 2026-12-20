using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 抉择的选项牌由卡在自己的文件里声明（Card.ChooseOneOptions）；引擎找选项时先看声明，再看留给上游卡的旧表（Loader/ChooseOneOptions）。
// 第一个这样写的是古夫的英雄技能「培育」（AV_205p，Sets/League/AV_205.cs）：抉择的英雄技能，两个分支各是一张 2 费法术。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ChooseOneOptionsProof
{
    private const string Guff = "AV_205", Nurture = "AV_205p", IceBlossom = "AV_205a", ValleyRoot = "AV_205pb";

    [GroupProof("choose-one-options")]
    internal static void Run()
    {
        MechanicProof.Registered(Nurture, IceBlossom, ValleyRoot);
        TheCardDeclaresItsOptions();
        TheTableStillAnswersForTheCardsNotMoved();
        TheHeroPowerOffersItsTwoOptions();
    }

    private static void TheCardDeclaresItsOptions()
    {
        var nurture = Cards.FromId(Nurture);
        Check(nurture.Type == CardType.HERO_POWER && nurture.ChooseOne && nurture.ChooseOneOptions.SequenceEqual(new[] { ValleyRoot, IceBlossom }),
            "Nurture is a Choose One Hero Power that declares Valley Root and Ice Blossom, in the order of its text");
        Check(ChooseOneOptions.Resolve(nurture).Select(card => card.Id).SequenceEqual(new[] { ValleyRoot, IceBlossom }),
            "the engine finds the options through the declaration");
        foreach (var (id, text) in new[] { (ValleyRoot, "Draw a card."), (IceBlossom, "Gain an empty Mana Crystal.") })
            Check(Cards.FromId(id).Type == CardType.SPELL && Cards.FromId(id).Cost == 2 && Cards.FromId(id).Text.Contains(text),
                $"{id} is a 2 mana spell: {Cards.FromId(id).Text.Replace("\n", " ")}");
    }

    // 从旧表搬过来的卡照旧按原来的顺序给出选项（这一条守住搬到声明后的顺序）。
    private static void TheTableStillAnswersForTheCardsNotMoved()
    {
        var declared = Cards.FromId("TRL_343");
        Check(declared != null && declared.ChooseOneOptions != null, "TRL_343 declares its options on the card (no longer answered by the table)");
        Check(ChooseOneOptions.Resolve(declared).Select(card => card.Id).SequenceEqual(new[] { "TRL_343at1", "TRL_343ct1", "TRL_343dt1", "TRL_343bt1" }),
            "and its four options come out in the order the table held them");
    }

    // 技能位列出两个分支；用第一个抽一张牌，用第二个得一个空的水晶；用过就累。
    private static void TheHeroPowerOffersItsTwoOptions()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Guff, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Guff));
        var offered = Offered(player);
        Check(offered.Select(t => t.ChooseOne).OrderBy(x => x).SequenceEqual(new[] { 1, 2 }), $"Nurture is offered as two branches: {string.Join(",", offered.Select(t => t.ChooseOne))}");
        int hand = player.HandZone.Count;
        Check(game.Process(offered.Single(t => t.ChooseOne == 1)), "the first branch is accepted");
        Check(player.HandZone.Count == hand + 1 && player.BaseMana == 11 && player.RemainingMana == 3,
            $"Valley Root drew a card and no crystal came: hand {hand} to {player.HandZone.Count}, {player.BaseMana} permanent, {player.RemainingMana} left");
        Check(Offered(player).Length == 0, "the power is exhausted");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        MechanicProof.Mana(player, 10);
        hand = player.HandZone.Count;
        int crystals = player.BaseMana;
        Check(game.Process(Offered(player).Single(t => t.ChooseOne == 2)), "the second branch is accepted next turn");
        Check(player.HandZone.Count == hand && player.BaseMana == crystals + 1 && player.RemainingMana == 8,
            $"Ice Blossom gave an empty Mana Crystal and drew nothing: {player.BaseMana - crystals} crystal, {player.RemainingMana} left");
        Check(Offered(player).Length == 0, "exhausted again");
    }

    // 当前英雄技能的动作（技能位上的技能不带来源），按类型取。
    private static HeroPowerTask[] Offered(Controller player) =>
        player.Options().OfType<HeroPowerTask>().ToArray();

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
