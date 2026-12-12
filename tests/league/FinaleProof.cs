using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 压轴（Actions/KeywordRules 的 Finale）的规则，一条一个场景；规则出处写在 KeywordRules 的说明里，最后一段是冒烟局。
// 卡自己的数值在 tests/league/Cards/。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class FinaleProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);


    private const string Chill = "ETC_369";       // 清冷音韵：3 费，恢复 8；压轴召唤 3/3 嘲讽
    private const string Elemental = "ETC_369t";
    private const string Maxitude = "ETC_206";    // 巅峰无限：2 费
    private const string Boogie = "ETC_318";      // 布吉舞乐：3 费
    private const string Musician = "ETC_831";    // 刺鬃乐师：1 费 1/3；压轴：你召唤的下一只野兽获得+1/+1

    [GroupProof("finale")]
    internal static void Run()
    {
        NoManaLeft();
        ManaLeft();
        CurrentCost();
        NeedNotSpend();
        CastByAnEffect();
        MinionOnPlay(true);
        MinionOnPlay(false);
        Smoke();
    }

    // 付完这张牌的费用以后剩 0 费：治疗之后压轴的部分发生。
    private static void NoManaLeft()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Chill);
        MechanicProof.Damage(game, player.Hero, 10);
        MechanicProof.Mana(player, 5, 2);                      // 剩 3，正好是这张牌的费用
        Check(player.RemainingMana == 3 && player.Hero.Health == 20, $"set up: 3 mana left, hero at {player.Hero.Health}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Chill), player.Hero);
        Check(player.Hero.Health == 28 && player.RemainingMana == 0, $"heals 8 and spends the last mana: hero {player.Hero.Health}, mana {player.RemainingMana}");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Elemental, "no mana left: the Finale part happens");
    }

    private static void ManaLeft()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Chill);
        MechanicProof.Damage(game, player.Hero, 10);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Chill), player.Hero);
        Check(player.Hero.Health == 28 && player.RemainingMana == 7, $"heals 8 and leaves 7 mana: hero {player.Hero.Health}, mana {player.RemainingMana}");
        Check(player.BoardZone.Count == 0, "mana left: the Finale part does not happen");
    }

    // 看这张牌现在的费用：被减过费的牌，剩下的法力等于减过的费用就是压轴。
    private static void CurrentCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Chill);
        var chill = MechanicProof.InHand(player, Chill);
        CostRules.AddModifier((Playable)chill, EffectOperator.SUB, 1);
        int cost = chill.Cost;
        MechanicProof.Damage(game, player.Hero, 10);
        MechanicProof.Mana(player, 5, 3);                      // 剩 2 = 减过的费用
        MechanicProof.Play(player, chill, player.Hero);
        Check(cost == 2 && player.RemainingMana == 0 && player.BoardZone.Count == 1,
            $"a discounted card is a Finale at its current cost: cost {cost}, mana left {player.RemainingMana}, elementals {player.BoardZone.Count}");
    }

    // 不要求真的花法力。
    private static void NeedNotSpend()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Wisp);
        MechanicProof.Mana(player, 0);
        Check(KeywordRules.Finale(player), "no mana at all is a Finale before anything is spent");
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(KeywordRules.Finale(player) && player.BoardZone.Count == 1, "a 0-cost play spends nothing and the Finale condition still holds");
        MechanicProof.Mana(player, 1);
        Check(!KeywordRules.Finale(player), "one mana left is not a Finale");
    }

    // 由效果施放的法术也判：施放的人当时剩 0 费就算。
    private static void CastByAnEffect()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player);
        MechanicProof.Damage(game, player.Hero, 10);
        MechanicProof.Mana(player, 0);
        Generic.CastSpell(player, game, (Spell)Entity.FromCard(player, Cards.FromId(Chill)), player.Hero, 0);
        Check(player.Hero.Health == 28 && player.BoardZone.Count == 1, "cast by an effect with no mana left: the Finale part happens");
        MechanicProof.Mana(player, 4);
        Generic.CastSpell(player, game, (Spell)Entity.FromCard(player, Cards.FromId(Chill)), player.Hero, 0);
        Check(player.Hero.Health == 30 && player.BoardZone.Count == 1, "cast by an effect with mana left: no second Elemental");
    }

    // 随从的压轴也是打出时判：刺鬃乐师花光法力打出来，下一只被召唤的野兽（不是打出的也算）获得+1/+1，只加一次，不是野兽的不消耗。
    private static void MinionOnPlay(bool finale)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Musician, MechanicProof.Taunt, MechanicProof.Raptor, MechanicProof.Boar);
        MechanicProof.Mana(player, finale ? 1 : 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Musician));
        Check(finale == (player.RemainingMana == 0), $"set up: mana left {player.RemainingMana}");
        var taunt = MechanicProof.InHand(player, MechanicProof.Taunt);
        var raptor = MechanicProof.InHand(player, MechanicProof.Raptor);
        var boar = MechanicProof.InHand(player, MechanicProof.Boar);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, taunt);
        MechanicProof.Play(player, raptor);
        MechanicProof.Play(player, boar);
        var beast = player.BoardZone.Single(m => m.Card.Id == MechanicProof.Raptor);
        var next = player.BoardZone.Single(m => m.Card.Id == MechanicProof.Boar);
        string label = finale ? "Finale" : "not a Finale";
        Check(beast.AttackDamage == (finale ? 4 : 3) && beast.BaseHealth == (finale ? 3 : 2),
            $"{label}: the first Beast summoned is {(finale ? "4/3" : "3/2")}: {beast.AttackDamage}/{beast.BaseHealth}");
        Check(next.AttackDamage == 1 && next.BaseHealth == 1, $"{label}: the Beast after it is 1/1");
    }

    // 冒烟：四张压轴卡加经典牌，贪心策略打对镜子。局局打完，四张都被打出过；记一下有多少次打出正好花光法力。
    private static void Smoke()
    {
        int finales = 0;
        var ids = new[] { Chill, Maxitude, Boogie, Musician };
        var run = MechanicProof.Smoke("finale", ids.Concat(MechanicProof.Classics.Take(11)).ToArray(), (game, task, smoke) => {
            if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Cost == task.Controller.RemainingMana) finales++;
        });
        foreach (string id in ids)
            Check(run.Played.GetValueOrDefault(id) > 0, "the Finale card was played: " + id);
        Console.WriteLine($"  plays that spent every mana left (Finale): {finales}");
    }
}
