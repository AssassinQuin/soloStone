using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 坚守桥梁（AV_338，引擎文件 Sets/League/AV_338.cs）：3 费圣骑士普通法术，
// 「使一个随从获得+2/+1和圣盾。直到回合结束，使其获得吸血。」
// 一张牌一组断言：卡表数值（3 费圣骑普通神圣法术；一条附魔 +2/+1，一条本回合的）、没有随从就出不了、
// 敌方随从也算合法目标、打在己方随从身上 1/1 变 3/2 带圣盾和吸血、回合结束吸血消失而 +2/+1 留下、
// 打在敌方随从身上它也获得圣盾和吸血、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HoldTheBridgeProof
{
    private const string Id = "AV_338";
    private const string Enchant = "AV_338e", TurnEnchant = "AV_338e2";
    private const string Wisp = MechanicProof.Wisp, Ogre = MechanicProof.Ogre;

    [GroupProof("card-AV_338")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant, TurnEnchant);
        Numbers();
        ItNeedsAMinion();
        FriendlyTarget();
        LifestealEndsWithTheTurn();
        EnemyTarget();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.PALADIN
            && card.Rarity == Rarity.COMMON && card[GameTag.SPELL_SCHOOL] == 5,
            $"Hold the Bridge is a 3 mana Paladin common Holy spell: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("+2/+1"),
            $"High Morale (AV_338e) is the +2/+1 enchantment: {enchant.Type}, {enchant.Text}");
        var turnEnchant = Cards.FromId(TurnEnchant);
        Check(turnEnchant.Type == CardType.ENCHANTMENT && turnEnchant[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            $"High Morale (AV_338e2) is the one-turn Lifesteal enchantment: {turnEnchant.Type}, one-turn {turnEnchant[GameTag.TAG_ONE_TURN_EFFECT]}");
    }

    // 场上没有随从就出不了（它要一个随从当目标）；敌方的随从也算。
    private static void ItNeedsAMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var spell = MechanicProof.InHand(player, Id);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, spell) == null, "no legal play with no minion on the board");
        var enemyWisp = LeagueCardsProof.Summon(game.Player2, Wisp);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, spell, enemyWisp) != null, "an enemy minion is a legal target");
    }

    // 打在自己的小精灵身上：1/1 变 3/2，圣盾和吸血都点亮，3 费付掉。
    private static void FriendlyTarget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var wisp = LeagueCardsProof.Summon(player, Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), wisp);
        Check(player.RemainingMana == 7, $"3 Mana Crystals were paid: {player.RemainingMana} left");
        Check(wisp.AttackDamage == 3 && wisp.Health == 2, $"the Wisp is 3/2: {wisp.AttackDamage}/{wisp.Health}");
        Check(wisp.HasDivineShield, "the Wisp has Divine Shield");
        Check(wisp.HasLifeSteal, "the Wisp has Lifesteal");
    }

    // 「直到回合结束」：回合结束吸血消失，+2/+1 和圣盾留下。
    private static void LifestealEndsWithTheTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var wisp = LeagueCardsProof.Summon(player, Wisp);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), wisp);
        Check(wisp.HasLifeSteal, "the Wisp has Lifesteal after the spell");
        MechanicProof.EndTurn(player);
        Check(!wisp.HasLifeSteal, "the Lifesteal is gone after the turn ends");
        Check(wisp.AttackDamage == 3 && wisp.Health == 2, $"the +2/+1 stays: {wisp.AttackDamage}/{wisp.Health}");
        Check(wisp.HasDivineShield, "the Divine Shield stays");
    }

    // 打在敌方随从身上：它获得 +2/+1、圣盾和本回合的吸血。
    private static void EnemyTarget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var ogre = LeagueCardsProof.Summon(game.Player2, Ogre);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.AttackDamage == 8 && ogre.Health == 8, $"the enemy Ogre is 8/8: {ogre.AttackDamage}/{ogre.Health}");
        Check(ogre.HasDivineShield && ogre.HasLifeSteal, "the enemy Ogre has Divine Shield and Lifesteal");
        MechanicProof.EndTurn(player);
        Check(!ogre.HasLifeSteal && ogre.AttackDamage == 8 && ogre.Health == 8,
            $"the enemy Ogre keeps the buff and loses the Lifesteal: {ogre.AttackDamage}/{ogre.Health}, lifesteal {ogre.HasLifeSteal}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("hold-the-bridge", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Hold the Bridge was played in the smoke games");
        Console.WriteLine("  Hold the Bridge was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
