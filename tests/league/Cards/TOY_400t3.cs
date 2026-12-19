using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 双刃斩击（TOY_400t3，引擎文件 Sets/League/TOY_400t3.cs）：0 费法术，初版印刷，
// 「Give your hero +1 Attack this turn. Add 'Second Slice' to your hand.」。
// 一张牌一组断言：卡表数值（0 费，初版；现代 1 费 +2）、打出给英雄 +1 攻击并给一张第二刀
// （0 费，同样的 +1）、第二刀打出去再 +1、回合结束攻击清零、注册表里没有第二刀的行
// （构造定义，见引擎文件类注释）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_400t3Proof
{
    private const string Id = "TOY_400t3";
    private const string Slice = "TOY_400t3t";   // 第二刀：构造的定义，注册表里没有

    [GroupProof("card-TOY_400t3")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        BuffsHeroAndGrantsSecondSlice();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.COMMON && !card.Collectible && card[GameTag.OUTCAST] != 1,
            $"first-edition Twin Slice is a 0 mana Demon Hunter spell: {card.Cost} mana, outcast tag {card[GameTag.OUTCAST]}");
        // 第二刀是构造的定义：tokens.txt 没列、facts 三份文件都没有行，注册表查不到（引擎文件类注释的总账）。
        MechanicProof.Registered(Slice);   // 行进 tokens.txt 后转正规登记（2026-12-19），不再是构造定义
    }

    // 打出：英雄 +1 攻击，手牌多一张 0 费的第二刀；第二刀再 +1；回合结束攻击清零。
    private static void BuffsHeroAndGrantsSecondSlice()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Check(player.Hero.AttackDamage == 0, "the hero starts at 0 attack");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.AttackDamage == 1, $"the hero gained +1 attack: {player.Hero.AttackDamage}");
        Check(player.RemainingMana == 10, $"0 Mana was paid: {player.RemainingMana} left");
        Check(player.HandZone.Count(c => c.Card.Id == Slice) == 1, "a Second Slice was added to the hand");
        var slice = player.HandZone.First(c => c.Card.Id == Slice);
        Check(slice.Cost == 0, $"Second Slice costs 0: {slice.Cost}");
        var play = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, slice);
        Check(play != null && game.Process(play), "Second Slice is playable");
        Check(player.Hero.AttackDamage == 2, $"the second slice stacked to +2: {player.Hero.AttackDamage}");
        MechanicProof.EndTurn(player);
        Check(player.Hero.AttackDamage == 0, $"the attack buff expired with the turn: {player.Hero.AttackDamage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("twin-slice-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Twin Slice was played in the smoke games");
        Console.WriteLine("  Twin Slice was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
