using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 符文匕首（SCH_301，引擎文件 Sets/League/SCH_301.cs）：2 费 1/3 的萨满武器，「在你的英雄攻击后，
// 在本回合中获得法术伤害+1。」
// 一张牌一组断言：有行为、卡表数值、英雄攻击后法术伤害 +1（火球多打 1 点）且英雄身上挂着本卡的
// 一回合附魔 SCH_301e、回合结束清零（附魔退场）、下回合攻击重新从 +1 计、多次攻击叠层、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RuneDaggerProof
{
    private const string Id = "SCH_301", Enchant = "SCH_301e", Fireball = "CS2_029", Ogre = MechanicProof.Ogre;

    [GroupProof("card-SCH_301")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        HeroAttackGainsSpellDamage();
        TurnEndResetsTheGain();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 2 && card[GameTag.ATK] == 1 && card[GameTag.DURABILITY] == 3
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.COMMON,
            $"Rune Dagger is a 2 mana 1/3 Shaman common weapon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("After your hero attacks, gain Spell Damage +1 this turn."), $"its text: {text}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            "the gain is carried by the one-turn enchantment SCH_301e");
    }

    // 英雄攻击后法术伤害 +1：火球（卡面 6 点）打到随从身上是 7 点；英雄身上挂着 SCH_301e。
    private static void HeroAttackGainsSpellDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Weapon != null && player.Hero.Weapon.Card.Id == Id, "the Rune Dagger is equipped");
        Check(player.CurrentSpellPower == 0, "no Spell Damage before the hero attacks");
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks with the dagger");
        Check(player.CurrentSpellPower == 1, $"after the hero attacks the Spell Damage is +1: {player.CurrentSpellPower}");
        Check(player.Hero.AppliedEnchantments.Any(e => e.Card.Id == Enchant),
            "the attack attached the one-turn enchantment to the hero");

        var minion = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), minion);
        Check(minion.Damage == 7, $"Fireball 6 carries the +1 Spell Damage: {minion.Damage} damage on a 6/7");
    }

    // 自己回合结束清零（附魔退场）；下回合英雄攻击重新从 +1 计。
    private static void TurnEndResetsTheGain()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks");
        Check(player.CurrentSpellPower == 1, "the attack granted +1 Spell Damage");
        MechanicProof.EndTurn(player);
        Check(player.CurrentSpellPower == 0, $"the turn end cleared the gain: {player.CurrentSpellPower}");
        Check(!player.Hero.AppliedEnchantments.Any(e => e.Card.Id == Enchant), "the enchantment expired with the turn");
        MechanicProof.EndTurn(foe);
        Check(player.CurrentSpellPower == 0, "it stays clear on the opponent's turn");
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks again next turn");
        Check(player.CurrentSpellPower == 1, $"the new turn's attack grants +1 again: {player.CurrentSpellPower}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("rune-dagger", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Rune Dagger was equipped in the smoke games");
        Console.WriteLine("  Rune Dagger was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
