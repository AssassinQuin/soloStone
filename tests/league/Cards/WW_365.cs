using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 不许乱动（WW_365，引擎文件 Sets/League/WW_365.cs）：2 费圣骑士稀有神圣法术，可交易，
// 「将一个随从的攻击力和生命值变为1。快枪：然后对其造成$1点伤害。」一组断言：卡表数值、目标变 1/1、
// 快枪时再打 1 点（1/1 死掉）、不是快枪时只变 1/1、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WW_365Proof
{
    private const string Id = "WW_365", Enchant = "WW_365e";

    [GroupProof("card-WW_365")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        SetsToOneAndOne();
        QuickdrawDealsOneMore();
        NoQuickdrawNoDamage();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 2 && card.Class == CardClass.PALADIN
            && card.Rarity == Rarity.RARE && card[GameTag.SPELL_SCHOOL] == 5 && card[GameTag.TRADEABLE] == 1,
            $"Hold Still is a 2 mana Paladin rare Holy Tradeable spell: {card.Cost} mana, {card.Class}, school {card[GameTag.SPELL_SCHOOL]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Implemented, $"WW_365e is the 1/1 enchantment: {enchant.Type}");
    }

    private static void SetsToOneAndOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var ogre = LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(enemy);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.AttackDamage == 1 && ogre.Health == 1,
            $"the targeted Ogre becomes 1/1: {ogre.AttackDamage}/{ogre.Health}");
    }

    private static void QuickdrawDealsOneMore()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var ogre = LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.Zone == enemy.GraveyardZone && enemy.BoardZone.IsEmpty,
            $"Quickdraw deals 1 more to the 1/1 and kills it: {ogre.Zone?.Type}");
    }

    private static void NoQuickdrawNoDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var ogre = LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(enemy);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.Zone == enemy.BoardZone && ogre.AttackDamage == 1 && ogre.Health == 1 && ogre.Damage == 0,
            $"without Quickdraw the Ogre stays a 1/1 alive: {ogre.AttackDamage}/{ogre.Health}, damage {ogre.Damage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("hold-still", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Hold Still was played in the smoke games");
        System.Console.WriteLine("  Hold Still was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
