using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 能量灌注（EX1_194，引擎文件 Sets/League/EX1_194.cs）：4 费牧师免费法术，「使一个随从获得+2/+6。」
// 一张牌一组断言：卡表数值（4 费牧师免费神圣法术；附魔 +2/+6）、没有随从就出不了、敌方随从也算合法目标、
// 打在己方 3/2 的迅猛龙身上变 5/8、打在敌方 6/7 的食人魔身上变 8/13、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class PowerInfusionProof
{
    private const string Id = "EX1_194", Enchant = "EX1_194e";
    private const string Raptor = MechanicProof.Raptor, Ogre = MechanicProof.Ogre;

    [GroupProof("card-EX1_194")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        ItNeedsAMinion();
        FriendlyAndEnemyTargets();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 4 && card.Class == CardClass.PRIEST
            && card.Rarity == Rarity.FREE && card[GameTag.SPELL_SCHOOL] == 5,
            $"Power Infusion is a 4 mana Priest free Holy spell: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("+2/+6"),
            $"Power Infusion (EX1_194e) is the +2/+6 enchantment: {enchant.Type}, {enchant.Text}");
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
        var enemyRaptor = LeagueCardsProof.Summon(game.Player2, Raptor);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, spell, enemyRaptor) != null, "an enemy minion is a legal target");
    }

    // 己方 3/2 的迅猛龙变 5/8；敌方 6/7 的食人魔变 8/13。
    private static void FriendlyAndEnemyTargets()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var raptor = LeagueCardsProof.Summon(player, Raptor);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), raptor);
        Check(player.RemainingMana == 6, $"4 Mana Crystals were paid: {player.RemainingMana} left");
        Check(raptor.AttackDamage == 5 && raptor.Health == 8, $"my Raptor is 5/8: {raptor.AttackDamage}/{raptor.Health}");

        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.AttackDamage == 8 && ogre.Health == 13, $"the enemy Ogre is 8/13: {ogre.AttackDamage}/{ogre.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("power-infusion", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Power Infusion was played in the smoke games");
        Console.WriteLine("  Power Infusion was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
