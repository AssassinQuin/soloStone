using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 被禁锢的安塔恩（TOY_400t4，引擎文件 Sets/League/TOY_400t4.cs）：5 费 10/6 恶魔，休眠 2 回合，
// 「When this awakens, deal 10 damage randomly split among all enemies.」。
// 一张牌一组断言：卡表数值、打出后睡着（还剩 2 回合）、过一整轮还睡着（剩 1 回合）、
// 第三回合自己回合开始时醒来并把 10 点全给敌方英雄（对面空场）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_400t4Proof
{
    private const string Id = "TOY_400t4";

    [GroupProof("card-TOY_400t4")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SleepsTwoTurnsThenSplitsTen();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.RARE && !card.Collectible && card[GameTag.CARDRACE] == (int)Race.DEMON
            && card[GameTag.ATK] == 10 && card[GameTag.HEALTH] == 6,
            $"Imprisoned Antaen is a 5 mana 10/6 Demon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 打出睡着，计数在自己的回合开始走：第 2 回合剩 1，第 3 回合醒来，10 点全给空场的敌方英雄。
    private static void SleepsTwoTurnsThenSplitsTen()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var antaen = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(antaen.IsDormant && DormantRules.TurnsRemaining(antaen) == 2,
            $"the Antaen is dormant with 2 turns remaining: {DormantRules.TurnsRemaining(antaen)}");
        Check(foe.Hero.Health == 30, "nothing is dealt while it sleeps");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(antaen.IsDormant && DormantRules.TurnsRemaining(antaen) == 1,
            $"one of my turns passed, 1 turn remaining: {DormantRules.TurnsRemaining(antaen)}");
        Check(foe.Hero.Health == 30, "still nothing dealt");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(!antaen.IsDormant, "the Antaen awoke at the start of my third turn");
        Check(antaen.AttackDamage == 10 && antaen.Health == 6, $"it is a 10/6 awake: {antaen.AttackDamage}/{antaen.Health}");
        Check(foe.Hero.Health == 20, $"the 10 damage fell on the empty enemy side's hero: {foe.Hero.Health} health");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("imprisoned-antaen-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Imprisoned Antaen was played in the smoke games");
        Console.WriteLine("  Imprisoned Antaen was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
