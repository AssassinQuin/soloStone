using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 智慧圣契（BT_025，引擎文件 Sets/League/BT_025.cs）：2 费圣骑士稀有法术，「使一个随从获得+1/+1，以及“亡语：将一张‘智慧圣契’置入你的手牌”。」
// 一张牌一组断言：卡表数值、要有随从当目标、附魔跟着随从、随从死了亡语往手牌里加一张、打在敌方随从上是对方拿到、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LibramOfWisdomProof
{
    private const string Id = "BT_025";
    private const string Enchant = "BT_025e";
    private const string Coin = MechanicProof.Coin, Boar = MechanicProof.Boar;

    [GroupProof("card-BT_025")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        ItNeedsAMinion();
        TheBuffAndTheDeathrattle();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.PALADIN && card.Rarity == Rarity.RARE
            && card[GameTag.SPELL_SCHOOL] == 5 && card.Text.Contains("Deathrattle"),
            $"Libram of Wisdom is a 2 mana Paladin rare Holy spell: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("+1/+1") && enchant.Text.Contains("Libram of Wisdom"),
            $"Light's Wisdom is the enchantment: {enchant.Type}, {enchant.Text}");
    }

    // 场上没有随从就出不了（它要一个随从当目标）；敌方的随从也算。
    private static void ItNeedsAMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var libram = MechanicProof.InHand(player, Id);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, libram) == null, "no legal play with no minion on the board");
        var enemyBoar = LeagueCardsProof.Summon(game.Player2, Boar);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, libram, enemyBoar) != null, "an enemy minion is a legal target");
    }

    // 打在自己的野猪身上：野猪 2/2，活着的时候手牌不变；野猪死了，手牌里多一张智慧圣契。
    // 打在敌方随从身上：随从死了，是对方拿到（读法，见卡文件）。
    private static void TheBuffAndTheDeathrattle()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Coin);
        var boar = LeagueCardsProof.Summon(player, Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), boar);
        Check(player.RemainingMana == 8 && boar.Zone == player.BoardZone && boar.AttackDamage == 2 && boar.Health == 2,
            $"the Boar is 2/2 and 2 Mana Crystals were paid: {boar.AttackDamage}/{boar.Health}, {player.RemainingMana} left");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Coin }), $"nothing is added while the Boar lives: {string.Join(", ", MechanicProof.Hand(player))}");
        MechanicProof.Damage(game, boar, 2);
        Check(boar.Zone == player.GraveyardZone && MechanicProof.Hand(player).SequenceEqual(new[] { Coin, Id }),
            $"the Boar died and a Libram of Wisdom is in the hand: {string.Join(", ", MechanicProof.Hand(player))}");

        var enemyBoar = LeagueCardsProof.Summon(foe, Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), enemyBoar);
        Check(enemyBoar.AttackDamage == 2 && enemyBoar.Health == 2, $"the enemy Boar is 2/2: {enemyBoar.AttackDamage}/{enemyBoar.Health}");
        MechanicProof.Damage(game, enemyBoar, 2);
        Check(MechanicProof.Hand(foe).Contains(Id) && !MechanicProof.Hand(player).Contains(Id),
            $"the Libram goes to the enchanted minion's controller: foe {string.Join(", ", MechanicProof.Hand(foe))}, player {string.Join(", ", MechanicProof.Hand(player))}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("libram-of-wisdom", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Libram of Wisdom was played in the smoke games");
        Console.WriteLine("  Libram of Wisdom was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
