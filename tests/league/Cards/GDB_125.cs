using System;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 治疗石（GDB_125，引擎文件 Sets/League/GDB_125.cs）：0 费术士史诗邪能法术，可交易，
// 「可交易 恢复你的英雄在本回合中受到的所有伤害。（恢复0点）」
// 一张牌一组断言：卡表数值、没受伤时打了不变、本回合受 3 点回到满、受伤并回过血后仍回到满（计数是受伤的总量，
// 不是缺失的量）、每个回合结束计数清零（上一回合和对手回合里受的伤都不恢复，只恢复本回合的那部分）、
// 护甲挡掉的不算、可交易换牌抽一张、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HealthstoneProof
{
    private const string Id = "GDB_125";

    [GroupProof("card-GDB_125")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NoDamageNothingHappens();
        RestoreThisTurnsDamage();
        DamageAlreadyHealedBackStillCounts();
        CounterClearsAtTurnEnd();
        DamageTakenOnTheOpponentsTurnIsNotThisTurn();
        ArmorAbsorbedDamageDoesNotCount();
        Trade();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.WARLOCK
            && card.Rarity == Rarity.EPIC && card[GameTag.SPELL_SCHOOL] == 7 && card[GameTag.TRADEABLE] == 1,
            $"Healthstone is a 0 mana Warlock epic Fel spell, tradeable: {card.Cost} mana, class {card.Class}, "
            + $"rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}, tradeable {card[GameTag.TRADEABLE]}");
        string text = Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Restore all damage your hero has taken this turn"), $"the card text is the card face's: {text}");
    }

    // 满血时打：什么都不发生（Healing 页 Notes：restore to a character at maximum health has no effect）。
    private static void NoDamageNothingHappens()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hero = player.Hero;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        Check(hero.Damage == 0 && hero.DamageTakenThisTurn == 0, "the hero is undamaged");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(hero.Damage == 0 && hero.Health == 30 && hero.Armor == 0,
            $"an undamaged hero is unchanged: health {hero.Health}, damage {hero.Damage}, armor {hero.Armor}");
    }

    // 本回合受 3 点，打了回到满。
    private static void RestoreThisTurnsDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hero = player.Hero;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Damage(game, hero, 3);
        Check(hero.Damage == 3 && hero.DamageTakenThisTurn == 3,
            $"3 damage taken this turn: damage {hero.Damage}, counter {hero.DamageTakenThisTurn}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(hero.Damage == 0 && hero.Health == 30, $"back to full: health {hero.Health}, damage {hero.Damage}");
    }

    // 受 10 点、又回上去 4 点：打的还是 10（缺失只剩 6），回到满。
    private static void DamageAlreadyHealedBackStillCounts()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hero = player.Hero;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Damage(game, hero, 10);
        hero.TakeHeal(Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp)), 4);
        game.DeathProcessingAndAuraUpdate();
        Check(hero.Damage == 6 && hero.DamageTakenThisTurn == 10,
            $"10 taken this turn, 4 healed back: damage {hero.Damage}, counter {hero.DamageTakenThisTurn}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(hero.Damage == 0 && hero.Health == 30,
            $"the counter is what it restores, so the hero reaches full: health {hero.Health}, damage {hero.Damage}");
    }

    // 计数在自己回合结束时清零：上一回合受的 3 点打了不恢复（英雄还是 27）；再受 3 点只恢复这 3 点（不到满）。
    private static void CounterClearsAtTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hero = player.Hero;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Id);
        MechanicProof.Damage(game, hero, 3);
        Check(hero.DamageTakenThisTurn == 3, "3 damage taken on turn one");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(hero.Damage == 3 && hero.DamageTakenThisTurn == 0,
            $"the counter cleared at the end of its owner's turn: damage {hero.Damage}, counter {hero.DamageTakenThisTurn}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Id));
        Check(hero.Damage == 3 && hero.Health == 27,
            $"last turn's damage is not restored: health {hero.Health}, damage {hero.Damage}");
        MechanicProof.Damage(game, hero, 3);
        Check(hero.Damage == 6 && hero.DamageTakenThisTurn == 3,
            $"3 more taken this turn: damage {hero.Damage}, counter {hero.DamageTakenThisTurn}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Id));
        Check(hero.Damage == 3 && hero.Health == 27,
            $"only this turn's 3 are restored, the rest stays: health {hero.Health}, damage {hero.Damage}");
    }

    // 「本回合」是当前这个回合：对手的回合里挨的 5 点，到自己的回合不算，打了不恢复。
    // 引擎每个回合结束时把两个英雄的计数都清零（2026-12-13 以前只清当前玩家的，那 5 点会留到自己的下个回合）。
    private static void DamageTakenOnTheOpponentsTurnIsNotThisTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hero = player.Hero;
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.Damage(game, hero, 5);
        Check(hero.Damage == 5 && hero.DamageTakenThisTurn == 5,
            $"the hero took 5 during the opponent's turn: damage {hero.Damage}, counter {hero.DamageTakenThisTurn}");
        MechanicProof.EndTurn(game.Player2);
        Check(hero.DamageTakenThisTurn == 0,
            $"on its owner's next turn the counter is zero again: {hero.DamageTakenThisTurn}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(hero.Damage == 5 && hero.Health == 25,
            $"damage taken on the opponent's turn is not restored: health {hero.Health}, damage {hero.Damage}");
    }

    // 护甲挡掉的伤害不算：10 点甲吃下 5 点，打治疗石什么都不恢复；再吃 8 点（甲 5 + 血 3），恢复的是那 3 点。
    private static void ArmorAbsorbedDamageDoesNotCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hero = player.Hero;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Id);
        MechanicProof.Armor(player, 10);
        MechanicProof.Damage(game, hero, 5);
        Check(hero.Armor == 5 && hero.Damage == 0 && hero.DamageTakenThisTurn == 5,
            $"the armor absorbed it and it still counts (wiki Armor page): armor {hero.Armor}, damage {hero.Damage}, counter {hero.DamageTakenThisTurn}");
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Id));
        Check(hero.Armor == 5 && hero.Damage == 0 && hero.Health == 30,
            $"absorbed damage restores nothing: health {hero.Health}, armor {hero.Armor}");
        MechanicProof.Damage(game, hero, 8);
        Check(hero.Armor == 0 && hero.Damage == 3 && hero.DamageTakenThisTurn == 13,
            $"what gets through is counted and the absorbed hit stays counted: armor {hero.Armor}, damage {hero.Damage}, counter {hero.DamageTakenThisTurn}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Id));
        Check(hero.Damage == 0 && hero.Health == 30 && hero.Armor == 0,
            $"the hero is back to full once the armor is spent: health {hero.Health}, damage {hero.Damage}, armor {hero.Armor}");
    }

    // 可交易：花 1 点法力，它洗回牌库，抽上来一张。
    private static void Trade()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var card = MechanicProof.InHand(player, Id);
        Check(card.Card[GameTag.TRADEABLE] == 1, "Healthstone is Tradeable by its card data");
        int deck = player.DeckZone.Count;
        var trade = player.Options().OfType<TradeCardTask>().SingleOrDefault(t => t.Source.Id == card.Id);
        Check(trade != null, "trading Healthstone is a legal action");
        Check(game.Process(trade), "trading Healthstone is accepted");
        Check(card.Zone.Type == Zone.DECK && player.DeckZone.Count == deck,
            $"the traded card is shuffled into the deck and a card is drawn: deck {player.DeckZone.Count} of {deck}");
        Check(player.HandZone.All(c => c.Card.Id != Id), "the hand no longer holds it");
        Check(player.UsedMana == 1, $"trading costs 1 mana: {player.UsedMana} used");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("healthstone", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Healthstone was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
