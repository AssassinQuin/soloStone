using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 少年惯偷（SCH_708，引擎文件 Sets/League/SCH_708.cs）：2 费 3/1 的中立普通随从，
// 「潜行，亡语：将一个3/1并具有潜行的幽灵置入你的手牌。」一组断言：卡表数值、亡语加幽灵进手、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SCH_708Proof
{
    private const string Id = "SCH_708", Token = "SCH_708t";

    [GroupProof("card-SCH_708")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        DeathrattleAddsTheGhost();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 2 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 1
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.STEALTH] == 1
            && card[GameTag.DEATHRATTLE] == 1,
            $"Sneaky Delinquent is a 2 mana 3/1 neutral common with Stealth and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && token[GameTag.ATK] == 3 && token[GameTag.HEALTH] == 1 && token[GameTag.STEALTH] == 1,
            $"Spectral Delinquent is a 3/1 with Stealth: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    private static void DeathrattleAddsTheGhost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].HasStealth, "the Delinquent comes down with Stealth");
        Check(MechanicProof.Hand(player).All(id => id != Token), "no Ghost is in hand while it lives");
        MechanicProof.Damage(game, player.BoardZone[0], 1);
        Check(player.BoardZone.IsEmpty && MechanicProof.Hand(player).Contains(Token),
            $"the Deathrattle adds a Spectral Delinquent to the hand: {string.Join(", ", MechanicProof.Hand(player))}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("sneaky-delinquent", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Sneaky Delinquent was played in the smoke games");
        System.Console.WriteLine("  Sneaky Delinquent was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
