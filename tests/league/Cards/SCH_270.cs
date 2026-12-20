using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 始生研习（SCH_270，引擎文件 Sets/League/SCH_270.cs）：1 费法术，「发现一张法术伤害随从牌。
// 你的下一张法术伤害随从牌法力值消耗减少（1）点。」
// 一张牌一组断言：有行为、卡表数值、发现挂着时选项全是法术伤害随从、选中的进手牌、
// 减费附魔挂上后手里所有法术伤害随从便宜 (1)（非法术伤害的不便宜）、打出一张法术伤害随从消费掉
// （之后手里剩下的回到原价）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class PrimordialStudiesProof
{
    private const string Id = "SCH_270", Enchant = "SCH_270e";
    private const string Drake = "EX1_284";     // 碧蓝幼龙：5 费法术伤害+1 随从
    private const string Ogre = MechanicProof.Ogre;   // 6 费 6/7，没有法术伤害

    [GroupProof("card-SCH_270")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        DiscoversSpellDamageMinions();
        TheNextSpellDamageMinionCostsOneLess();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        // 双职业（法师/萨满）的卡表 cardClass 是 NEUTRAL，多职业位在别的标签里。
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Class == CardClass.NEUTRAL,
            $"Primordial Studies is a 1 mana Mage/Shaman dual-class spell: {card.Cost} mana, class {card.Class}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Discover a Spell Damage minion.") && text.Contains("Your next one costs (1) less."),
            $"its text: {text}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Implemented && enchant.Type == CardType.ENCHANTMENT,
            "the next-costs-less enchantment SCH_270e is an implemented enchantment");
        Check(enchant[GameTag.TAG_ONE_TURN_EFFECT] == 0,
            "the discount has no this-turn wording and the row carries no one-turn tag");
    }

    // 发现挂着：候选全是「法术伤害」随从（SPELLPOWER >= 1）；选中的进手牌；施放后附魔挂到玩家身上。
    private static void DiscoversSpellDamageMinions()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));

        var offers = Offers(game, player);
        Check(offers.Count > 0, "the Discover offers at least one minion");
        Check(offers.All(o => o is Minion && o[GameTag.SPELLPOWER] >= 1),
            $"every offer is a Spell Damage minion: {string.Join(", ", offers.Select(o => o.Card.Id))}");
        Console.WriteLine($"  Primordial Studies pool: {offers.Count} Spell Damage minions offered: {string.Join(", ", offers.Select(o => o.Card.Id))}");
        var picked = MechanicProof.Answer(game, player);
        Check(picked.Zone == player.HandZone && picked is Minion && picked[GameTag.SPELLPOWER] >= 1,
            $"the discovered Spell Damage minion went to the hand: {picked.Card.Id}");
        Check(player.AppliedEnchantments.Any(e => e.Card.Id == Enchant),
            "casting the spell attached the discount enchantment to its owner");
    }

    // 减费：回答发现之后（附魔此刻才挂上）手里的法术伤害随从（碧蓝幼龙 5、发现的随从）都便宜 (1)，
    // 没有法术伤害的随从不便宜；打出一张法术伤害随从消费掉，之后手里的回到原价。
    private static void TheNextSpellDamageMinionCostsOneLess()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Drake, Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var picked = MechanicProof.Answer(game, player);         // 发现答完，减费附魔挂上
        var drake = MechanicProof.InHand(player, Drake);
        var ogre = MechanicProof.InHand(player, Ogre);
        Check(player.AppliedEnchantments.Any(e => e.Card.Id == Enchant),
            "the answered discover attached the discount enchantment");
        Check(drake.Cost == drake.Card.Cost - 1,
            $"the hand's Spell Damage minion is discounted by (1): {drake.Card.Cost} -> {drake.Cost}");
        Check(ogre.Cost == ogre.Card.Cost, $"a minion without Spell Damage is not discounted: {ogre.Cost}");
        Check(picked.Cost == picked.Card.Cost - 1, "the discovered minion is discounted too");

        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, drake);               // 打出一张法术伤害随从：消费掉减费
        Check(!player.AppliedEnchantments.Any(e => e.Card.Id == Enchant),
            "playing a Spell Damage minion consumed the discount enchantment");
        Check(picked.Zone == player.HandZone && picked.Cost == picked.Card.Cost,
            $"the remaining Spell Damage minion is back at full cost: {picked.Cost}");
    }

    private static System.Collections.Generic.IReadOnlyList<IPlayable> Offers(Game game, Controller player) =>
        game.GetPendingDecisions().First(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)
            .Options.Select(o => (IPlayable)game.IdEntityDic[o.EntityId]).ToArray();

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("primordial-studies", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Primordial Studies was played in the smoke games");
        Console.WriteLine("  Primordial Studies was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
