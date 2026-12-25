using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 玛瑟里顿（未发售版）（TOY_647，引擎文件 Sets/League/TOY_647.cs）的逐卡证明：卡表数值、卡面文本、
// 休眠定义钉在卡上（2 回合、无唤醒条件、监听 TOY_647e3）、TOY_647e3 行在表；打出当场睡着还剩 2 回合、
// 不可触碰；自己回合结束对所有敌人打 3（对面的回合结束不发）、一整轮过后剩 1 回合、第二段 3 点照发、
// 第三回合开始醒来（12/12、可被打），醒后的回合结束不再打；末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MagtheridonUnreleasedProof
{
    private const string Id = "TOY_647";
    private const string Overtime = "TOY_647e3";

    [GroupProof("card-TOY_647")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Overtime);
        Numbers();
        SleepsTwoTurnsBlastingEveryOwnTurnEnd();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 8 && card[GameTag.ATK] == 12 && card[GameTag.HEALTH] == 12
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.LEGENDARY,
            $"Magtheridon, Unreleased is a 8 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} demon hunter legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card.Dormant != null && card.Dormant.Turns == 2 && card.Dormant.ConditionId == null
            && card.Dormant.WhileDormantId == Overtime,
            "the card sleeps 2 turns on entry and carries TOY_647e3 as the while-dormant listener");
        var enchant = Cards.FromId(Overtime);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.AssetId == 104969,
            $"the listener is an exported enchantment card: {enchant.Type}, dbf {enchant.AssetId}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Dormant for 2 turns. While Dormant, deal 3 damage to all enemies at the end of your turn."), $"its text: {text}");
    }

    // 打出睡着（剩 2 回合、不可触碰）；第 1 回合结束对所有敌人 3 点（两个敌方小精灵死、英雄掉 3、
    // 自己的小精灵没事）；对面的回合结束不发；第 2 回合剩 1、回合结束再发 3；第 3 回合开始醒来
    // （12/12、不再不可触碰），醒后的回合结束不再发。
    private static void SleepsTwoTurnsBlastingEveryOwnTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var magtheridon = player.BoardZone.Single(m => m.Card.Id == Id);
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var wisp1 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        var wisp2 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(magtheridon.IsDormant && DormantRules.TurnsRemaining(magtheridon) == 2 && magtheridon[GameTag.UNTOUCHABLE] == 1,
            $"Magtheridon is dormant on entry with 2 turns remaining: {DormantRules.TurnsRemaining(magtheridon)}");
        Check(foe.Hero.Health == 30, "nothing is dealt while it is being played");

        MechanicProof.EndTurn(player);
        Check(wisp1.Zone.Type == Zone.GRAVEYARD && wisp2.Zone.Type == Zone.GRAVEYARD,
            "the end-of-turn blast killed both enemy wisps (3 over 1 health)");
        Check(foe.Hero.Health == 27, $"the blast took 3 off the enemy hero: {foe.Hero.Health} health");
        Check(mine.Health == 1, "my own wisp is not an enemy and stays untouched");

        MechanicProof.EndTurn(foe);
        Check(mine.Health == 1 && foe.Hero.Health == 27,
            "the opponent's turn end fires nothing: no new damage anywhere");
        Check(magtheridon.IsDormant && DormantRules.TurnsRemaining(magtheridon) == 1,
            $"one of my turns passed, 1 turn remaining: {DormantRules.TurnsRemaining(magtheridon)}");

        MechanicProof.EndTurn(player);
        Check(foe.Hero.Health == 24, $"the second blast took 3 more off the enemy hero: {foe.Hero.Health} health");

        MechanicProof.EndTurn(foe);
        Check(!magtheridon.IsDormant && magtheridon[GameTag.UNTOUCHABLE] == 0,
            "Magtheridon awoke at the start of my third turn");
        Check(magtheridon.AttackDamage == 12 && magtheridon.Health == 12,
            $"it is a 12/12 awake: {magtheridon.AttackDamage}/{magtheridon.Health}");

        MechanicProof.EndTurn(player);
        Check(foe.Hero.Health == 24, "the awakened Magtheridon deals nothing at the turn end");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("magtheridon-unreleased", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Magtheridon, Unreleased was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
