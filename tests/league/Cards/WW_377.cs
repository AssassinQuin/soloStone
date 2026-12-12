using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 热浪来袭（WW_377，引擎文件 Sets/League/WW_377.cs）：2 费法师法术（火焰）。
// 「造成2点伤害，命中一个敌方随从及其相邻随从。快速射击：改为命中所有敌人。」快速射击本身的规则在 QuickdrawProof。
internal static class WW_377Proof
{
    private const string Id = "WW_377";
    private const string Kobold = "CS2_142";     // 2 费 2/2，法术伤害 +1

    [GroupProof("card-WW_377")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 2 && card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card[GameTag.SPELL_SCHOOL] == 2 && card[(GameTag)2905] == 1,
            $"2 mana Mage Fire spell with Quickdraw: {card.Cost} mana, school {card[GameTag.SPELL_SCHOOL]}, quickdraw tag {card[(GameTag)2905]}");
        Neighbours(false);
        Neighbours(true);
    }

    // 不是快速射击：目标和它两边的各受 2 点，再远的不受；有法术伤害 +1 时是 3 点。
    private static void Neighbours(bool spellDamage)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var board = new[] { LeagueCardsProof.Summon(enemy, MechanicProof.Ogre), LeagueCardsProof.Summon(enemy, MechanicProof.Ogre),
            LeagueCardsProof.Summon(enemy, MechanicProof.Ogre), LeagueCardsProof.Summon(enemy, MechanicProof.Ogre) };
        int amount = spellDamage ? 3 : 2;
        if (spellDamage) LeagueCardsProof.Summon(player, Kobold);
        MechanicProof.SetHand(player, Id);
        var heat = MechanicProof.InHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(enemy);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, heat, board[1]);
        Check(board[0].Damage == amount && board[1].Damage == amount && board[2].Damage == amount && board[3].Damage == 0 && enemy.Hero.Health == 30,
            $"{(spellDamage ? "with Spell Damage +1 it deals 3" : "it deals 2")} to the target and its neighbours, nothing to the rest or the hero: "
            + $"{string.Join("/", board.Select(m => m.Damage))}, hero {enemy.Hero.Health}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
