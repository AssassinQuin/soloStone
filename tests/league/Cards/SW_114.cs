using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 强行透支（SW_114，引擎文件 Sets/League/SW_114.cs，行为复用 CORE_SW_114）：1 费萨满法术，可交易，
// 「解锁你过载的法力水晶，并造成等量的伤害。」
// 一张牌一组断言：有行为、卡表数值（可交易、受法术伤害加成）、解锁两处过载并按和打伤害、法术伤害加成
// 加成伤害、没有过载就不打伤害、可交易牌真交易（进牌库、抽替代牌）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class OverdraftWildProof
{
    private const string Id = "SW_114", Bloom = "SCH_427", OgreMagi = "CS2_197";   // 闪电绽放：0 费过载（2）；奥术巨人奥术畸体 4/4 法强 +1

    [GroupProof("card-SW_114")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        UnlocksAndDealsTheSum();
        SpellDamageBoostsIt();
        WithoutOverloadItDealsNothing();
        TradingSwapsItIntoTheDeck();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Class == CardClass.SHAMAN
            && card.Rarity == Rarity.EPIC,
            $"Overdraft is a 1 mana Shaman epic spell: {card.Cost} mana");
        Check(card[GameTag.TRADEABLE] == 1 && card[GameTag.AFFECTED_BY_SPELL_POWER] == 1,
            $"it is Tradeable and boosted by Spell Damage: {card[GameTag.TRADEABLE]}, {card[GameTag.AFFECTED_BY_SPELL_POWER]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("<b>", "").Replace("</b>", "").Replace("[x]", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Unlock your Overloaded Mana Crystals to deal that much damage."), $"its text: {text}");
    }

    // 上一回合欠 2（现在锁 2）、这一回合再欠 2：解锁后两处都清零，伤害按和打 4 点。
    private static void UnlocksAndDealsTheSum()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Bloom, Bloom);
        MechanicProof.Mana(player, 0);
        // 两张闪电绽放同名同卡：InHand 用 Single，两张在场会炸；拿第一张（下面再欠 2 的那句同款写法）。
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Bloom));          // 欠 2
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.OverloadLocked == 2 && player.OverloadOwed == 0,
            $"next turn starts with 2 locked crystals: locked {player.OverloadLocked}, owed {player.OverloadOwed}");
        // 补上水晶但不清锁住的那两颗（MechanicProof.Mana 会把 OverloadLocked 清零）：
        // 锁 2 的时候 RemainingMana 是 1-2=-1，0 费的闪电绽放都放不出来；实战里 0 费牌在过载下照放。
        player.BaseMana = 10; player.UsedMana = 0;
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Bloom));   // 再欠 2
        Check(player.OverloadLocked == 2 && player.OverloadOwed == 2, "a new Overload adds to the owed crystals");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(foe.Hero.Damage == 4, $"unlocking 2 locked + 2 owed crystals deals their sum: {foe.Hero.Damage} damage");
        Check(player.OverloadLocked == 0 && player.OverloadOwed == 0,
            $"both kinds of overloaded crystals are unlocked: locked {player.OverloadLocked}, owed {player.OverloadOwed}");
    }

    // 法术伤害加成加在伤害上（wiki Overdraft 页备注）：场上一个法术伤害 +1，同样 4 点过载打 5 点。
    private static void SpellDamageBoostsIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, OgreMagi);
        game.DeathProcessingAndAuraUpdate();
        Check(player.CurrentSpellPower == 1, "Ogre Magi grants +1 Spell Damage");
        MechanicProof.SetHand(player, Id, Bloom, Bloom);
        MechanicProof.Mana(player, 0);
        // 两张同名的绽放：第一张用 First 取（InHand 的 Single 见两张会炸），打出第一张后第二张才唯一。
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Bloom));
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Bloom));
        player.BaseMana = 10; player.UsedMana = 0;   // 本回合的法力已用完：强行透支是 1 费，补上水晶
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(foe.Hero.Damage == 5, $"4 overloaded crystals + 1 Spell Damage: {foe.Hero.Damage} damage");
    }

    // 没有过载就什么都不打（0 点伤害，法术照常结算）。
    private static void WithoutOverloadItDealsNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(foe.Hero.Damage == 0 && player.OverloadLocked == 0 && player.OverloadOwed == 0,
            "with nothing overloaded the unlock deals no damage");
    }

    // 可交易：交易后牌进牌库、抽一张替代牌。
    private static void TradingSwapsItIntoTheDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        MechanicProof.Mana(player, 1);
        var trade = player.Options().OfType<TradeCardTask>().SingleOrDefault(t => t.Source.Card.Id == Id);
        Check(trade != null, "the Tradeable card offers a trade option");
        Check(game.Process(trade), "the trade was accepted");
        Check(player.HandZone.Any(c => c.Card.Id == Id) == false && player.DeckZone.Any(c => c.Card.Id == Id),
            "the traded Overdraft left the hand and sits in the deck");
        // 交易是把这张牌换进牌库再抽一张替代牌：手里留下的 Wisp 加抽上来的那张，共两张。
        Check(player.HandZone.Count == 2 && player.HandZone.Any(c => c.Card.Id == MechanicProof.Wisp),
            $"the trade drew one replacement card on top of the Wisp that stayed: {player.HandZone.Count} cards in hand");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("overdraft-wild", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Overdraft was played in the smoke games");
        Console.WriteLine("  Overdraft was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
