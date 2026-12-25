using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

// 补水（WW_823，引擎文件 Sets/League/WW_823.cs）的逐卡证明：卡表数值、卡面文本、治疗 7 的目标面
// （友方英雄/敌方英雄/随从、上限不溢出）、快枪复原两水晶的三个面（当回合抽的从手里打出才复原、
// 上回合就在手里的不复原、由效果施放的不复原），末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RehydrateProof
{
    private const string Id = "WW_823";

    [GroupProof("card-WW_823")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        HealsSevenOnAnyCharacter();
        HealDoesNotOvertargetMaxHealth();
        QuickdrawRefreshesTwoCrystals();
        HandCardFromLastTurnIsNotQuickdraw();
        CastByEffectIsNotQuickdraw();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。法术行没有攻血；法术学派和快枪标记一并钉住。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2
            && card.Class == CardClass.DRUID && card.Rarity == Rarity.COMMON,
            $"Rehydrate is a 2 mana druid common spell: {card.Cost} mana");
        Check(card[GameTag.SPELL_SCHOOL] == 4, $"its spell school is Nature (4): {card[GameTag.SPELL_SCHOOL]}");
        Check(card[(GameTag)2905] == 1, "the card table row carries the QUICKDRAW tag (2905)");
        Check(card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY), "Rehydrate requires a target");
        Check(Clean(card.Text).Contains("Restore #7 Health. Quickdraw: Refresh 2 Mana Crystals."), $"its text: {Clean(card.Text)}");
    }

    private static void HealsSevenOnAnyCharacter()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Damage(game, player.Hero, 10);
        Check(player.Hero.Health == 20, "setup: my hero is at 20");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.Hero);
        Check(player.Hero.Health == 27, $"friendly hero healed by 7: {player.Hero.Health}");

        game = MechanicProof.NewGame();
        player = game.Player1;
        foe = game.Player2;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Damage(game, foe.Hero, 10);
        Check(foe.Hero.Health == 20, "setup: the enemy hero is at 20");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(foe.Hero.Health == 27, $"enemy hero healed by 7: {foe.Hero.Health}");
    }

    // 治疗不超过上限：受伤 4 的 3/5 嘲讽白板只回到 5。
    private static void HealDoesNotOvertargetMaxHealth()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var taunt = LeagueCardsProof.Summon(player, MechanicProof.Taunt);
        Check(taunt.Health == 5, "setup: the taunt dummy is a fresh 3/5");
        MechanicProof.Damage(game, taunt, 4);
        Check(taunt.Health == 1, "setup: the taunt dummy is at 1");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), taunt);
        Check(taunt.Health == 5, $"heal capped at max health: {taunt.Health}");
        Check(player.Hero.Health == 30, "the hero was not healed");
    }

    // 快枪复原两个水晶：这回合进的手牌、从手里打出——先花 2，再复原 2，法力回到 8。
    private static void QuickdrawRefreshesTwoCrystals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10, used: 2);
        Check(player.RemainingMana == 8, "setup: 2 of 10 crystals used");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.Hero);
        Check(player.RemainingMana == 8, $"spent 2 on the spell, refreshed 2 back: {player.RemainingMana}");
    }

    // 上回合就在手里的不复原：治疗照发，法力停在花掉的 6。
    private static void HandCardFromLastTurnIsNotQuickdraw()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.Mana(player, 10, used: 2);
        Check(player.RemainingMana == 8, "setup: 2 of 10 crystals used");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.Hero);
        Check(player.RemainingMana == 6, $"healed but no refresh for a card that sat in hand: {player.RemainingMana}");
    }

    // 由效果施放的不复原：手牌戳记在（这回合进的），但没有「打出」。
    private static void CastByEffectIsNotQuickdraw()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10, used: 2);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Damage(game, player.Hero, 10);
        Check(player.Hero.Health == 20, "setup: my hero is at 20");
        var spell = (Spell)MechanicProof.InHand(player, Id);
        SabberStoneCore.Actions.Generic.CastSpell(player, game, spell, player.Hero, 0);
        game.ProcessTasks();
        Check(player.Hero.Health == 27, "the effect cast still healed for 7");
        Check(player.RemainingMana == 8, $"an effect cast is not a play, no refresh: {player.RemainingMana}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("rehydrate-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Rehydrate was played in the smoke games");
    }

    private static string Clean(string text) => System.Text.RegularExpressions.Regex.Replace(
        (text ?? "").Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
