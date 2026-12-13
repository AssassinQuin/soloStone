using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 锋鳞（TTN_924，引擎文件 Sets/League/TTN_924.cs）：3 费 2/4 的中立史诗龙，「卡牌的法力值消耗不能低于（2）点。」
// 下限的规则场景在 CostFloorProof，这里一张牌一组断言：卡表数值、它进战场之后双方手牌里的牌、照新费用付钱、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RazorscaleProof
{
    private const string Id = "TTN_924";
    private const string Coin = MechanicProof.Coin, Boar = MechanicProof.Boar, Ogre = MechanicProof.Ogre;

    [GroupProof("card-TTN_924")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        InPlayItHoldsEveryCardAtTwo();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC && card[GameTag.CARDRACE] == (int)Race.DRAGON
            && card[GameTag.BATTLECRY] == 0,
            $"Razorscale is a 3 mana 2/4 neutral epic Dragon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
        Check(card.Text.Contains("less than (2)"), $"its text: {card.Text.Replace("\n", " ")}");
    }

    // 它进战场：两边手牌里少于 2 的牌都是 2；照这个费用付钱。
    private static void InPlayItHoldsEveryCardAtTwo()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id, Coin, Boar, Ogre);
        MechanicProof.SetHand(foe, Coin, Boar, Ogre);
        game.DeathProcessingAndAuraUpdate();
        Check(Costs(player, Coin, Boar, Ogre) == "0,1,6" && Costs(foe, Coin, Boar, Ogre) == "0,1,6",
            $"before it is played: {Costs(player, Coin, Boar, Ogre)} and {Costs(foe, Coin, Boar, Ogre)}");
        MechanicProof.Mana(player, 10);
        var razorscale = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, razorscale);
        Check(razorscale.Zone == player.BoardZone && player.RemainingMana == 7, "Razorscale is in play, 3 Mana Crystals paid");
        Check(Costs(player, Coin, Boar, Ogre) == "2,2,6" && Costs(foe, Coin, Boar, Ogre) == "2,2,6",
            $"in play: {Costs(player, Coin, Boar, Ogre)} and the opponent's {Costs(foe, Coin, Boar, Ogre)}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Boar));
        Check(player.RemainingMana == 5 && player.BoardZone.Count == 2, $"the 1 mana Boar was played for 2: {player.RemainingMana} left");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("razorscale", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Razorscale was played in the smoke games");
        Console.WriteLine("  Razorscale was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Costs(Controller player, params string[] ids) =>
        string.Join(",", ids.Select(id => player.HandZone.First(c => c.Card.Id == id).Cost));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
