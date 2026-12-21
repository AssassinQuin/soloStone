using System;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 玉莲帮刺客（CFM_634，引擎文件 Sets/League/CFM_634.cs）：5 费 5/5 的潜行史诗随从，攻击杀死随从后重新
// 获得潜行。潜行是卡表修正（基础卡文件这一版没带 STEALTH，卡表 mechanics 带了），基行文件把它写回卡定义。
// 一张牌一组断言：潜行在卡定义上（bool 与 tag 两个位）、身份数值、入场自带潜行、攻击杀死随从后重新潜行。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CFM_634Proof
{
    private const string Id = "CFM_634";

    [GroupProof("card-CFM_634")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        KillAndRestealth();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Stealth && card[GameTag.STEALTH] == 1,
            "Lotus Assassin carries Stealth on its card definition: bool " + card.Stealth + ", tag " + card[GameTag.STEALTH]);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.EPIC,
            $"Lotus Assassin is a 5 mana 5/5 rogue epic: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 入场自带潜行（读卡定义的 bool），摘掉后攻击杀死一个随从，AFTER_ATTACK 触发把潜行装回去。
    private static void KillAndRestealth()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var wisp = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);   // 0 费 1/1 的祭品
        game.DeathProcessingAndAuraUpdate();
        var assassin = LeagueCardsProof.Summon(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(assassin.HasStealth, "Lotus Assassin enters play stealthed from its card definition");
        assassin.HasStealth = false;                                   // 攻击本来就会摘掉，先摘掉好验「重新获得」
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, assassin, wisp)), "the attack is accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(wisp.Zone == foe.GraveyardZone && assassin.HasStealth,
            $"after killing a minion Lotus Assassin gains Stealth again: target dead={wisp.Zone == foe.GraveyardZone}, stealth={assassin.HasStealth}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
