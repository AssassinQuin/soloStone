using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 脱罪力证（REV_504，引擎文件 Sets/League/REV_504.cs）：3 费法师冰霜法术，卡表文本「直到你的下个回合，你的英雄每次
// 只会受到1点伤害。」施放给英雄挂附魔 REV_504e，到自己的下个回合开始自摘。规则的出处和读法在
// Actions/DamageCapRules.cs 的注释里；规则场景（场上的活化铠甲、沉默、伤害转移者博尔夫·碎盾、寒冰屏障）在
// DamageCapProof。这里一张牌一组断言：卡表数值、施放后大伤害只掉 1、多段伤害逐段各算、自己的下个回合开始就失效、
// 对面再打一张也各管各的、有护甲时、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SolidAlibiProof
{
    private const string Id = "REV_504", Enchant = "REV_504e";

    [GroupProof("card-REV_504")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        OneBigHitLosesOne();
        EachHitIsJudgedOnItsOwn();
        ItExpiresAtTheStartOfMyNextTurn();
        TheOpponentsCopyManagesItsOwnHero();
        WithArmorTheCapAppliesBeforeTheArmor();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.MAGE
            && card.Rarity == Rarity.EPIC && card[GameTag.SPELL_SCHOOL] == 3,
            $"Solid Alibi is a 3 mana Mage epic Frost spell: {card.Cost} mana, {card.Class}, {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Until your next turn, your hero can only take 1 damage at a time."), $"its text: {text}");

        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT, "Solid Alibi's enchantment is an Enchantment");
        string enchantText = System.Text.RegularExpressions.Regex.Replace(enchant.Text.Replace("[x]", ""), @"\s+", " ");
        Check(enchantText.Contains("Your hero only takes 1 damage at a time until the start of your next turn."),
            $"its text: {enchantText}");
    }

    // 施放后一发 5 点只掉 1，附魔挂在英雄身上。
    private static void OneBigHitLosesOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        CastIt(player);
        Check(EnchantCount(player) == 1, "the enchantment is attached to the hero after the cast");
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 29, $"the 5 damage hit lost 1: {player.Hero.Health}");
    }

    // 多段伤害逐段各算：三发各 1 点掉 3，再来一发 2 点掉 1。
    private static void EachHitIsJudgedOnItsOwn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        CastIt(player);
        for (int hit = 0; hit < 3; hit++)
        {
            MechanicProof.Damage(game, player.Hero, 1);
            Check(player.Hero.Health == 29 - hit, $"hit {hit + 1} of 1 damage is its own event: {player.Hero.Health}");
        }
        MechanicProof.Damage(game, player.Hero, 2);
        Check(player.Hero.Health == 26, $"the 2 damage hit lost 1: {player.Hero.Health}");
    }

    // 期限是「直到你的下个回合开始」：对手的整个回合都受保护，自己的下个回合一开始附魔就撤了。
    private static void ItExpiresAtTheStartOfMyNextTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        CastIt(player);
        MechanicProof.EndTurn(player);
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 29, $"still capped on the opponent's turn: {player.Hero.Health}");
        Check(EnchantCount(player) == 1, "the enchantment is still on the hero");

        MechanicProof.EndTurn(game.Player2);
        Check(EnchantCount(player) == 0, "the enchantment left at the start of my next turn");
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 24, $"a hit after the expiry loses 5 again: {player.Hero.Health}");
    }

    // 对面再打一张也各管各的：两个英雄各挂着一张自己的附魔，各自的一发 5 点都只掉 1。
    private static void TheOpponentsCopyManagesItsOwnHero()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        CastIt(player);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Id);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Id));
        Check(EnchantCount(foe) == 1 && EnchantCount(player) == 1, "each hero carries its own enchantment");
        MechanicProof.Damage(game, foe.Hero, 5);
        Check(foe.Hero.Health == 29, $"the foe's hero is capped by the foe's copy: {foe.Hero.Health}");
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 29, $"my hero is capped by my copy: {player.Hero.Health}");
    }

    // 有护甲时上限先压、护甲从压过的数目里扣：甲 3 掉 1；甲 1 时整发被甲吸掉（甲 0、血不掉）。
    private static void WithArmorTheCapAppliesBeforeTheArmor()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        CastIt(player);
        MechanicProof.Armor(player, 3);
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Armor == 2 && player.Hero.Health == 30,
            $"the capped hit took 1 from the 3 Armor: {player.Hero.Armor} Armor, {player.Hero.Health} Health");

        var game2 = MechanicProof.NewGame();
        var player2 = game2.Player1;
        CastIt(player2);
        MechanicProof.Armor(player2, 1);
        MechanicProof.Damage(game2, player2.Hero, 5);
        Check(player2.Hero.Armor == 0 && player2.Hero.Health == 30,
            $"the capped hit was absorbed by the whole Armor: {player2.Hero.Armor} Armor, {player2.Hero.Health} Health");
    }

    private static void Smoke()
    {
        // 冒烟：15 个 id 各两张打对镜子，局局要打完（Smoke 自己断言）；脱罪力证打没打只打印不断言——
        // 它改的是伤害的上限，不是贪心策略看重的可见状态。
        var run = MechanicProof.Smoke("solid-alibi", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine($"  Solid Alibi was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void CastIt(Controller player)
    {
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
    }

    private static int EnchantCount(Controller player) =>
        (player.Hero.AppliedEnchantments ?? Enumerable.Empty<SabberStoneCore.Model.Entities.Enchantment>())
        .Count(e => e.Card.Id == Enchant);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
