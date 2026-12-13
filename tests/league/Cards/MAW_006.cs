using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 异议（MAW_006，引擎文件 Sets/League/MAW_006.cs）：3 费的法师奥秘，「当你的对手使用一张随从牌时，反制该随从」。
// 反制的规则场景在 CounterProof，这里一张牌一组断言：卡表数值、进秘密区、拦对手的下一张随从、翻开、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ObjectionProof
{
    private const string Id = "MAW_006";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor, Fireball = "CS2_029";

    [GroupProof("card-MAW_006")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        CountersTheOpponentsNextMinionOnce();
        DoesNotCounterASpell();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card[GameTag.SECRET] == 1 && card.Class == CardClass.MAGE
            && card.Rarity == Rarity.RARE,
            $"Objection! is a 3 mana Mage Secret: {card.Cost} mana, Secret {card[GameTag.SECRET]}, {card.Class}, {card.Rarity}");
        Check(card.Text.Contains("Counter"), $"its text counters: {card.Text.Replace("\n", " ")}");
    }

    // 打出后进秘密区；对手打出的下一张随从被反制，奥秘翻开、进墓地；再打一张随从照常。
    private static void CountersTheOpponentsNextMinionOnce()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        var objection = (Spell)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, objection);
        Check(objection.Zone == player.SecretZone && player.RemainingMana == 7, "the Secret sits in the Secret zone, 3 Mana Crystals paid");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Raptor, Boar);
        MechanicProof.Mana(foe, 10);
        var raptor = (Minion)MechanicProof.InHand(foe, Raptor);
        MechanicProof.Play(foe, raptor);
        Check(foe.BoardZone.Count == 0 && raptor[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME, "the opponent's next minion is countered");
        Check(objection[GameTag.REVEALED] == 1 && objection.Zone == player.GraveyardZone && player.SecretZone.Count == 0,
            "the Secret is revealed and goes to the Graveyard");
        Check(foe.RemainingMana == 8, "the Mana Crystals were spent");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Boar));
        Check(foe.BoardZone.Count == 1, "the minion after it enters play");
    }

    // 它只反制随从：对手的法术照常。
    private static void DoesNotCounterASpell()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Fireball);
        MechanicProof.Mana(foe, 10);
        int health = player.Hero.Health;
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Fireball), player.Hero);
        Check(player.Hero.Health == health - 6, $"the spell went through: {health} to {player.Hero.Health}");
        Check(player.SecretZone.Count == 1, "the Secret is still in the Secret zone");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("objection", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Objection! was played in the smoke games");
        Console.WriteLine("  Objection! was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
