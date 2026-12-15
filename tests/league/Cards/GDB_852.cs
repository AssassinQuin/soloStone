using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 阿肯尼特的启示（GDB_852，引擎文件 Sets/League/GDB_852.cs）：1 费的德鲁伊法术，「抽一张牌。如果该牌是法术牌，
// 则其法力值消耗减少（1）点。」
// 断言：卡表数值、抽到的法术当场减 1 费且只此一张、抽到的随从不减费、满手打出去抽到的第 10 张照样落手并减费
// （这张牌自己打出的动作先腾出格子，抽到的那张不会烧掉）、冒烟。
internal static class GDB_852Proof
{
    private const string Id = "GDB_852";
    private const string Fireball = "CS2_029";   // 4 费法术
    private const string Raptor = "CS2_172";     // 2 费 3/2 随从

    [GroupProof("card-GDB_852")]
    internal static void Run()
    {
        Registered();
        Numbers();
        DrawnSpellCostsOneLess();
        DrawnMinionIsNotDiscounted();
        FullHandStillDrawsAndDiscounts();
        Smoke();
    }

    private static void Registered() => MechanicProof.Registered(Id);

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        // 法术学派是裸数字：奥术 = 1（引擎里没有 SpellSchool 枚举，口径同 GDB_862：NONE 0、ARCANE 1、FIRE 2…）。
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 1 && card.Class == CardClass.DRUID
            && card[GameTag.SPELL_SCHOOL] == 1,
            $"Arkonite Revelation is a 1 cost Arcane Druid spell: {card.Cost}, school {card[GameTag.SPELL_SCHOOL]}");
    }

    private static void DrawnSpellCostsOneLess()
    {
        // 整副牌库都是火球：发到手牌、SetHand 挪去牌库底的都无所谓，抽到的那张一定是火球。
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(Fireball), 30).ToList(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        var drawn = MechanicProof.InHand(player, Fireball);
        Check(drawn.Cost == 3, $"the drawn Fireball costs 3 after the discount: {drawn.Cost}");
        // 过一次结算还减着（附魔只挂在抽到的这一张上）。
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Fireball).Cost == 3, "the discount stays on the drawn spell");
    }

    private static void DrawnMinionIsNotDiscounted()
    {
        // 整副牌库都是淡水鳄：抽到的那张一定是随从。
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(Raptor), 30).ToList(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Raptor).Cost == 2,
            $"the drawn minion keeps its printed cost: {MechanicProof.InHand(player, Raptor).Cost}");
    }

    private static void FullHandStillDrawsAndDiscounts()
    {
        // 整副牌库都是火球，抽到的那张必然是火球。
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(Fireball), 30).ToList(), MechanicProof.Deck());
        var player = game.Player1;
        // 满手（10 张，启示在其中）：打出的动作先腾出一个格子，抽到的那张落进第 10 格，不烧牌也不抛异常。
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp,
            MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp,
            MechanicProof.Wisp, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.Count == 10, "the hand is full before the play");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 10, $"the drawn card filled the freed slot ({player.HandZone.Count} in hand)");
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Fireball).Cost == 3,
            $"the drawn spell is discounted even into a full hand: {MechanicProof.InHand(player, Fireball).Cost}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("arkonite-revelation", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine("  Arkonite Revelation was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
