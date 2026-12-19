using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 奥达奇战刃（TOY_913t1，引擎文件 Sets/League/TOY_913t1.cs）：3 费 2/3 吸血武器，初版印刷。
// 一张牌一组断言：卡表数值（3 费武器、恶魔猎手、非收集、吸血标签）、装上后 2/3、
// 打敌人英雄 2 点并给自己回 2（吸血）、耐久 3 → 2、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_913t1Proof
{
    private const string Id = "TOY_913t1";

    [GroupProof("card-TOY_913t1")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        LifestealHealsOnHeroAttack();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 3 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.FREE && !card.Collectible && card[GameTag.LIFESTEAL] == 1,
            $"Aldrachi Warblades is a 3 mana Demon Hunter free non-collectible Lifesteal weapon: "
            + $"{card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.DURABILITY]}, class {card.Class}, lifesteal {card[GameTag.LIFESTEAL]}");
        // 初版（品相完美）：3 点耐久。现代印制版 BT_921 / CORE_BT_921 是 2 点（补丁 17.0.0.45310）。
        Check(card[GameTag.DURABILITY] == 3, "the first-edition printing has 3 durability: " + card[GameTag.DURABILITY]);
    }

    // 装上（2/3），打了敌方英雄 2 点，吸血给自己回 2，耐久掉到 2。
    private static void LifestealHealsOnHeroAttack()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 25, $"the hero took 5 damage first: {player.Hero.Health} health");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var weapon = player.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == Id && weapon.AttackDamage == 2 && weapon.Durability == 3,
            $"the 2/3 weapon is equipped: {weapon?.AttackDamage}/{weapon?.Durability}");
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks the enemy hero");
        Check(foe.Hero.Health == 28, $"the attack dealt 2: {foe.Hero.Health} health");
        Check(player.Hero.Health == 27, $"Lifesteal healed the hero for 2: {player.Hero.Health} health");
        Check(weapon.Durability == 2, $"the weapon lost one durability: {weapon.Durability}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("aldrachi-warblades-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Aldrachi Warblades was played in the smoke games");
        Console.WriteLine("  Aldrachi Warblades was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
