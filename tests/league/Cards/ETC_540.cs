using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 烟火技师（ETC_540，引擎文件 Sets/League/ETC_540.cs）：4 费 2/5 中立，「在你施放一个法术后，随机将一张火焰法术牌置入你的手牌。」
// 断言：卡表数值；池子（可收集、有行为、火焰派系的法术，含火球术，打印厚度）；施放一个法术恰好进一张池里的火焰法术；
// 施放三个进三张；对手的法术不触发；满手时生成的牌在进手路上烧掉；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ETC_540Proof
{
    private const string Id = "ETC_540";
    private const string Fireball = "CS2_029";      // 4 费火焰法术，打 3
    private const string ArcaneIntellect = "CS2_023"; // 3 费法术，抽三张
    private const string Wisp = "CS2_231";

    [GroupProof("card-ETC_540")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        PoolIsFireSpells();
        OneCastAddsOneFireSpell();
        ThreeCastsAddThree();
        OpponentSpellDoesNotTrigger();
        FullHandBurnsTheGeneratedCard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 4 && card[GameTag.ATK] == 2
            && card[GameTag.HEALTH] == 5 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON
            && card[GameTag.TRIGGER_VISUAL] == 1,
            $"Pyrotechnician is a 4 mana 2/5 neutral common minion with a triggered effect: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void PoolIsFireSpells()
    {
        Card[] pool = Pyrotechnician.Pool;
        Check(pool.Length > 0 && pool.All(p => p.Type == CardType.SPELL && p.Collectible && p.Implemented
                && p[GameTag.SPELL_SCHOOL] == 2),
            $"the pool holds only implemented collectible Fire spells: {pool.Length} cards");
        Check(pool.Any(p => p.Id == Fireball), "Fireball is in the pool");
        Console.WriteLine($"  Pyrotechnician fire pool: {pool.Length} implemented collectible Fire spells: "
            + string.Join(", ", pool.Select(p => p.Id)));
    }

    private static void OneCastAddsOneFireSpell()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), opponent.Hero);
        string[] hand = MechanicProof.Hand(player);
        Check(hand.Length == 1 && Pyrotechnician.Pool.Any(p => p.Id == hand[0]),
            $"casting one spell adds exactly one Fire spell from the pool: hand [{string.Join(", ", hand)}]");
    }

    private static void ThreeCastsAddThree()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball, Fireball, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        for (int i = 0; i < 3; i++)
        {
            MechanicProof.Mana(player, 10);
            // 手里同时有三根火球：InHand 是 Single，撞多匹配会炸，这里取第一根。
            var fireball = player.HandZone.First(c => c.Card.Id == Fireball);
            MechanicProof.Play(player, fireball, opponent.Hero);
        }
        string[] hand = MechanicProof.Hand(player);
        Check(hand.Length == 3 && hand.All(id => Pyrotechnician.Pool.Any(p => p.Id == id)),
            $"casting three spells adds exactly three Fire spells: hand [{string.Join(", ", hand)}]");
    }

    private static void OpponentSpellDoesNotTrigger()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        LeagueCardsProof.SetHand(game, opponent, Fireball);
        MechanicProof.Mana(opponent, 10);
        MechanicProof.Play(opponent, MechanicProof.InHand(opponent, Fireball), player.Hero);
        Check(MechanicProof.Hand(player).Length == 0,
            $"the opponent's spell does not trigger the technician: hand [{string.Join(", ", MechanicProof.Hand(player))}]");
    }

    private static void FullHandBurnsTheGeneratedCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        // 十张手牌：技师、奥术智慧、八个小精灵。打出奥术智慧抽满手，之后的「施放一个法术后」在满手上发生，生成的牌被烧掉。
        MechanicProof.SetHand(player, new[] { Id, ArcaneIntellect }.Concat(Enumerable.Repeat(Wisp, 8)).ToArray());
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Play(player, MechanicProof.InHand(player, ArcaneIntellect));
        string[] hand = MechanicProof.Hand(player);
        Check(hand.Length == 10 && !hand.Any(id => Pyrotechnician.Pool.Any(p => p.Id == id)),
            $"with a full hand the generated Fire spell burns on the way in: hand {hand.Length} cards, none of them Fire");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke(Id, new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Pyrotechnician was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
