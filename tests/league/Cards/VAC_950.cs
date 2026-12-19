using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 抱石伙伴（VAC_950，引擎文件 Sets/League/VAC_950.cs）：7 费 6/7 的德鲁伊普通随从，
// 「突袭。嘲讽。如果你拥有至少十个法力水晶，则法力值消耗为（1）点。」
// 一张牌一组断言：卡表数值、九个水晶时 7 费、十个水晶时 1 费、水晶变回去费用跟着变回、
// 剩 1 费时按 1 费打得出、冒烟。读费用前先结算一次光环（SetHand 之后光环要等一拍）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class VAC_950Proof
{
    private const string Id = "VAC_950";

    [GroupProof("card-VAC_950")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        FullPriceAtNineCrystals();
        CostsOneAtTenCrystals();
        BackToFullPriceWhenCrystalsShrink();
        PlayableForOneMana();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 7
            && card.Class == CardClass.DRUID && card.Rarity == Rarity.COMMON
            && card[GameTag.CARDRACE] == (int)Race.ELEMENTAL && card[GameTag.RUSH] == 1 && card[GameTag.TAUNT] == 1,
            $"Bouldering Buddy is a 7 mana 6/7 Druid common Elemental with Rush and Taunt: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, class {card.Class}, rarity {card.Rarity}, race {card[GameTag.CARDRACE]}, "
            + $"rush {card[GameTag.RUSH]}, taunt {card[GameTag.TAUNT]}");
    }

    private static IPlayable BuddyInHand(Controller player) => MechanicProof.InHand(player, Id);

    private static int HandCost(Controller player)
    {
        player.Game.DeathProcessingAndAuraUpdate();
        return BuddyInHand(player).Cost;
    }

    // 九个水晶：还是 7 费。
    private static void FullPriceAtNineCrystals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 9);
        Check(HandCost(player) == 7, $"with 9 Mana Crystals it costs the printed 7: {HandCost(player)}");
    }

    // 十个水晶：设成 1 费。
    private static void CostsOneAtTenCrystals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 9);
        Check(HandCost(player) == 7, "with 9 Mana Crystals it costs 7");
        MechanicProof.Mana(player, 10);
        Check(HandCost(player) == 1, $"with 10 Mana Crystals it costs 1: {HandCost(player)}");
    }

    // 水晶被压回九个：费用跟着回到 7（条件是每次读费用时现判的）。
    private static void BackToFullPriceWhenCrystalsShrink()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        Check(HandCost(player) == 1, "with 10 Mana Crystals it costs 1");
        Generic.SetMaxMana(player, 9);
        Check(HandCost(player) == 7, $"with the maximum pressed back to 9 it costs 7 again: {HandCost(player)}");
    }

    // 剩 1 费、十个水晶：按 1 费付得出（打出后剩 0 费）。
    private static void PlayableForOneMana()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        Check(HandCost(player) == 1, "with 10 Mana Crystals it costs 1");
        MechanicProof.Mana(player, 10, used: 9);
        MechanicProof.Play(player, BuddyInHand(player));
        Check(player.RemainingMana == 0, $"one Mana was paid for it: {player.RemainingMana} left");
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1, "Bouldering Buddy entered the board");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("bouldering-buddy", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bouldering Buddy was played in the smoke games");
        Console.WriteLine("  Bouldering Buddy was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
