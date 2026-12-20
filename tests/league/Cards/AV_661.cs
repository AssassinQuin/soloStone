using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 征战平原（AV_661，引擎文件 Sets/League/AV_661.cs）：2 费恶魔猎手法术，「你的随从拥有+1攻击力。持续3回合。」
// 计时光环法术（AuraSpellRules，十字军光环同一条路）的一组断言：卡表数值与卡面文本、打出后我方全场随从
// +1 攻击（后来召唤的也算）、法术待在奥秘区、光环熬过我方前两个回合结束、我方第三个回合结束时到期进墓地、
// 敌方随从从不吃加成、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class FieldOfStrifeProof
{
    private const string Id = "AV_661";

    [GroupProof("card-AV_661")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TheAuraLiftsMyBoardOnly();
        TheAuraExhaustsOnMyThirdTurnEnd();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.RARE && card[GameTag.SPELL_SCHOOL] == 0,
            $"Field of Strife is a 2 mana Demon Hunter spell: {card.Cost} mana, class {card.Class}");
        Check(Text(card).Contains("Your minions have +1 Attack.") && Text(card).Contains("Lasts 3 turns."),
            $"its text: {Text(card)}");
    }

    // 打出后：我方小精灵 2 攻、嘲讽 4 攻；之后召唤的猛禽也带着光环进场 4 攻；敌方小精灵 1 攻不动。
    private static void TheAuraLiftsMyBoardOnly()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var guard = LeagueCardsProof.Summon(player, MechanicProof.Taunt);
        var theirs = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(mine.AttackDamage == 2 && guard.AttackDamage == 4,
            $"my minions carry +1 Attack: wisp {mine.AttackDamage}, taunt {guard.AttackDamage}");
        Check(theirs.AttackDamage == 1, "the enemy minion carries none");
        var later = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        Check(later.AttackDamage == 4, $"a minion summoned into the aura arrives lifted: {later.AttackDamage}");
        // 计时光环法术住在 SecretZone.Auras（引擎自己的 IsActive 与十字军光环的 proof 读的都是这一格），
        // 不在普通奥秘数组里，直接扫区看不到它。
        Check(player.SecretZone.Count == 0 && player.SecretZone.Auras.Count == 1 && player.SecretZone.Auras[0].Card.Id == Id,
            "the spell waits in the secret zone while its aura lasts");
    }

    // 持续 3 个我方回合：前两个我方回合结束光环都在，第三个我方回合结束时到期进墓地，第四个回合前加成已退。
    private static void TheAuraExhaustsOnMyThirdTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);                       // 第 1 个我方回合结束
        MechanicProof.EndTurn(foe);
        Check(mine.AttackDamage == 2, "the aura survives my first turn end");
        MechanicProof.EndTurn(player);                       // 第 2 个
        MechanicProof.EndTurn(foe);
        Check(mine.AttackDamage == 2, "the aura survives my second turn end");
        Check(player.SecretZone.Auras.Count == 1 && player.SecretZone.Auras[0].Card.Id == Id, "still waiting in the secret zone");
        MechanicProof.EndTurn(player);                       // 第 3 个：到期
        Check(player.SecretZone.Auras.Count == 0 && player.SecretZone.IsEmpty && player.GraveyardZone.Any(c => c.Card.Id == Id),
            "the third turn end exhausts it into the graveyard");
        MechanicProof.EndTurn(foe);
        Check(mine.AttackDamage == 1, "on my fourth turn the minion is back to its own Attack");
    }

    // 冒烟：光环在手时正常对局，我方随从打赢对面的对拼。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var theirs = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(mine.AttackDamage == 2, "the aura is still on in the smoke line");
        Check(game.Process(MinionAttackTask.Any(player, mine, theirs)), "the smoke line: the lifted wisp attacks");
        game.DeathProcessingAndAuraUpdate();
        Check(theirs.Zone.Type == Zone.GRAVEYARD && mine.Zone.Type == Zone.GRAVEYARD,
            "the lifted wisp is 2/1: it trades with the 1/1 and both die (the aura lifts attack, not health)");
    }

    private static string Text(Card card) => System.Text.RegularExpressions.Regex.Replace(
        card.Text.Replace("[x]", "").Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
