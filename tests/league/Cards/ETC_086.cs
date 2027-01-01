using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 强音雷象（ETC_086，引擎文件 Sets/League/ETC_086.cs）：10 费 6/12 的中立普通随从，野兽，
// 「嘲讽。亡语：对所有敌方随从造成3点伤害。」
// 一张牌一组断言：卡表数值、亡语对每个敌方随从打 3 点（英雄和己方随从不掉血）、敌方没有随从时空转、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ETC_086Proof
{
    private const string Id = "ETC_086";

    [GroupProof("card-ETC_086")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ThreeDamageToEveryEnemyMinion();
        NoEnemyMinions();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 10 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 12
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1,
            $"Amplified Elekk is a 10 mana 6/12 neutral common with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 对方场上是 MechanicProof.Wisp、MechanicProof.Raptor、MechanicProof.Ogre，己方另有一个 MechanicProof.Raptor：强音雷象死后
    // 敌方每个随从掉 3 点血，两个小随从死掉，6/7 剩 4 血；两个英雄和己方随从不掉血。
    private static void ThreeDamageToEveryEnemyMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var wisp = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        var raptor = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        var ogre = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        var elekk = player.BoardZone[0];
        Check(player.BoardZone.Count == 2 && elekk.Card.Id == Id && elekk.HasTaunt && elekk.AttackDamage == 6 && elekk.Health == 12,
            $"the Amplified Elekk is played as a 6/12 with Taunt: {elekk.AttackDamage}/{elekk.Health}");
        MechanicProof.Damage(game, elekk, 12);
        Check(elekk.Zone == player.GraveyardZone && wisp.Zone == foe.GraveyardZone && raptor.Zone == foe.GraveyardZone,
            "the Elekk and the 1/1 and 3/2 facing it are dead");
        Check(ReferenceEquals(ogre.Zone, foe.BoardZone) && ogre.Health == 4, $"the 6/7 is left at 4 Health: {ogre.Health}");
        Check(foe.Hero.Damage == 0 && player.Hero.Damage == 0 && ReferenceEquals(mine.Zone, player.BoardZone) && mine.Health == 2,
            $"the heroes and the own minion are untouched: enemy hero {foe.Hero.Damage}, own Raptor {mine.Health}");
    }

    // 敌方没有随从：亡语没有对象，英雄不掉血，对局照常往下走。
    private static void NoEnemyMinions()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 12);
        Check(foe.Hero.Damage == 0 && player.BoardZone.IsEmpty && foe.BoardZone.IsEmpty,
            $"nothing is damaged: enemy hero {foe.Hero.Damage}");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("amplified-elekk", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), seeds: 32);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Amplified Elekk was played in the smoke games");
        Console.WriteLine("  Amplified Elekk was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
