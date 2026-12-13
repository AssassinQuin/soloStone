using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 上游的基础卡在联赛对局里出过的错，修好一条钉一条。来源是 2026-12-13 那 39,060 局完全可模拟的对战（追踪表第 3 节）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueBaseCardsProof
{
    private const string Tiger = "TRL_309", TigerToken = "TRL_309t";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-base-cards")]
    internal static void Run()
    {
        SpiritOfTheTiger();
        Console.WriteLine("PASS league base cards: Spirit of the Tiger summons its Tiger through the engine, a 0/0 dies at once,"
            + " and the Tiger's definition is never changed");
    }

    // 猛虎之灵（TRL_309）：你施放法术之后，召唤一个属性值等于其法力值消耗的虎。硬币召出来的 0/0 当场死掉；
    // 以前它被直接放进战场，0 血的虎一直留着（野猪术对 N'Zoth Rogue 的 7 局没打完）。数值记在虎自己的实体上，不改共享的定义。
    private static void SpiritOfTheTiger()
    {
        var game = LeagueCardsProof.NewGame(true, Tiger);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Tiger, MechanicProof.Coin, "CS2_025");
        LeagueCardsProof.Summon(player, Tiger);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Coin));
        Check(player.BoardZone.All(minion => minion.Card.Id != TigerToken), "a 0-Cost spell leaves no Tiger on the board: the 0/0 dies at once");
        Check(player.BoardZone.All(minion => minion.Health > 0), "nothing on the board is at 0 health");
        Check(Cards.FromId(TigerToken).ATK == 1 && Cards.FromId(TigerToken).Health == 1, "the Tiger's definition is not changed");

        // 火焰爆裂的费用从卡表读；虎的属性值等于它。
        IPlayable explosion = MechanicProof.InHand(player, "CS2_025");
        int cost = explosion.Cost;
        MechanicProof.Play(player, explosion);
        var tiger = player.BoardZone.SingleOrDefault(minion => minion.Card.Id == TigerToken);
        Check(tiger != null, "the spell summons a Tiger");
        Console.WriteLine($"  the Tiger after a {cost}-Cost spell: {tiger.AttackDamage}/{tiger.Health}");
        Check(tiger.AttackDamage == cost && tiger.Health == cost, $"its stats equal the spell's Cost: {cost}/{cost}, got {tiger.AttackDamage}/{tiger.Health}");
        Check(Cards.FromId(TigerToken).ATK == 1 && Cards.FromId(TigerToken).Health == 1, "the definition still reads 1/1");
    }
}
