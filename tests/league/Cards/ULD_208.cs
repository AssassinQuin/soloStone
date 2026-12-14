using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 卡塔图防御者（ULD_208，引擎文件 Sets/League/ULD_208.cs，登记在 LeagueCards.cs）：6 费 3/4 的中立稀有随从，亡灵，
// 「嘲讽，复生。亡语：为你的英雄恢复#3点生命值。」
// 一张牌一组断言：有行为、卡表数值、亡语回 3 点血、复生回来是 1 血且再死一次不重复复生、回血按上限封顶、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ULD_208Proof
{
    private const string Id = "ULD_208";

    [GroupProof("card-ULD_208")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power?.DeathrattleTask != null, "Khartut Defender has a behaviour: a Deathrattle");
        Numbers();
        HealAndReborn();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1
            && card[GameTag.REBORN] == 1,
            $"Khartut Defender is a 6 mana 3/4 neutral rare with Taunt, Reborn and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 英雄先掉 5 点血（25/30）。防御者死掉：亡语回 3 点（28），然后复生回来是 1 血。再死一次：又回 3 点，封顶回到满血，不再复生。
    private static void HealAndReborn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == player.Hero.BaseHealth - 5, $"the hero is 5 below full: {player.Hero.Health}/{player.Hero.BaseHealth}");
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var defender = player.BoardZone[0];
        Check(defender.Card.Id == Id && defender.HasTaunt && defender[GameTag.REBORN] == 1, "the Khartut Defender itself has Taunt and Reborn");
        MechanicProof.Damage(game, defender, 4);
        Check(defender.Zone == player.GraveyardZone && player.Hero.Health == player.Hero.BaseHealth - 2,
            $"the Deathrattle restores 3 Health: {player.Hero.Health}/{player.Hero.BaseHealth}");
        var reborn = player.BoardZone[0];
        Check(player.BoardZone.Count == 1 && reborn.Card.Id == Id && reborn.Health == 1 && reborn[GameTag.HAS_BEEN_REBORN] == 1 && reborn.HasTaunt,
            $"Reborn brings it back as a 1 Health Taunt: {reborn.Health}/{reborn.BaseHealth} Health, {player.BoardZone.Count} minion");
        MechanicProof.Damage(game, reborn, 1);
        Check(player.BoardZone.IsEmpty && player.Hero.Health == player.Hero.BaseHealth,
            $"the second death heals again up to full ({player.Hero.Health}/{player.Hero.BaseHealth}) and there is no second Reborn: {player.BoardZone.Count} minions");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("khartut-defender", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Khartut Defender was played in the smoke games");
        Console.WriteLine("  Khartut Defender was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
