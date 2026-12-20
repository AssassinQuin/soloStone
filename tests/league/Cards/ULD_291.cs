using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 腐化水源（ULD_291，引擎文件 Sets/League/ULD_291.cs，登记在 LeagueCards.cs）：1 费萨满传说任务，
// 「任务：使用6张战吼牌。奖励：维尔纳尔之心。」
// 一张牌一组断言：三张卡（任务、维尔纳尔之心 ULD_291p、附魔 ULD_291pe）都有行为与卡表数值、
// 任务进任务位、战吼牌推进而非战吼牌不推进、六张后当场换上维尔纳尔之心并退场、
// 技能当回合让战吼触发两次（精灵弓箭手的战吼在 2 血迅猛龙身上打出 2 点）、回合结束收走、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CorruptTheWatersProof
{
    private const string Id = "ULD_291", Heart = "ULD_291p", Enchant = "ULD_291pe";
    private const string Archer = "CS2_189";   // 精灵弓箭手：1 费 1/1，战吼打 1 点

    [GroupProof("card-ULD_291")]
    internal static void Run()
    {
        var quest = Cards.FromId(Id);
        Check(quest.Implemented && quest.Power?.Trigger != null, "Corrupt the Waters has a behaviour: a progress Trigger");
        Check(Cards.FromId(Heart).Implemented && Cards.FromId(Enchant).Implemented,
            "Heart of Vir'naal and its enchantment have behaviours");
        Numbers();
        BattlecryPlaysProgressAndSwapThePower();
        TheHeartPowerDoublesBattlecriesForTheTurn();
        Smoke();
    }

    private static void Numbers()
    {
        var quest = Cards.FromId(Id);
        Check(quest.Type == CardType.SPELL && quest.Cost == 1 && quest.Class == CardClass.SHAMAN
            && quest.Rarity == Rarity.LEGENDARY && quest[GameTag.QUEST] == 1,
            $"Corrupt the Waters is a 1 mana Shaman legendary quest: {quest.Cost} mana");
        Check(quest[GameTag.QUEST_PROGRESS_TOTAL] == 6 && quest[(GameTag)1089] == 54370,
            $"it wants 6 Battlecry cards and its reward is dbf 54370: total {quest[GameTag.QUEST_PROGRESS_TOTAL]}, reward {quest[(GameTag)1089]}");
        string text = System.Text.RegularExpressions.Regex.Replace(quest.Text.Replace("<b>", "").Replace("</b>", "").Replace("[x]", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Quest: Play 6 Battlecry cards.") && text.Contains("Heart of Vir'naal."), $"its text: {text}");
        var heart = Cards.FromId(Heart);
        Check(heart.Type == CardType.HERO_POWER && heart.Cost == 2,
            $"Heart of Vir'naal is a 2 mana Hero Power: {heart.Cost} mana, type {heart.Type}");
        string heartText = System.Text.RegularExpressions.Regex.Replace(heart.Text.Replace("<b>", "").Replace("</b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(heartText.Contains("Your Battlecries trigger twice this turn."), $"its text: {heartText}");
        var pe = Cards.FromId(Enchant);
        Check(pe.Type == CardType.ENCHANTMENT && pe[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            $"the enchantment is a one-turn enchantment: {pe[GameTag.TAG_ONE_TURN_EFFECT]}");
    }

    // 六张战吼牌推进六格：第六张当场换上维尔纳尔之心、任务退场进墓地。非战吼牌不推进。
    private static void BattlecryPlaysProgressAndSwapThePower()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Archer, Archer, Archer, Archer, Archer, Archer, MechanicProof.Wisp);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var quest = player.SecretZone.Quest;
        Check(quest != null && quest.Card.Id == Id, "the quest sits in the quest slot");
        Check(quest[GameTag.QUEST_PROGRESS] == 0, "the quest starts at 0");

        // 一张非战吼牌（小精灵）不推进。
        MechanicProof.Mana(player, 0);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(quest[GameTag.QUEST_PROGRESS] == 0, $"a Wisp play did not advance the quest: {quest[GameTag.QUEST_PROGRESS]}");

        for (int i = 0; i < 6; i++)
        {
            MechanicProof.Mana(player, 1);
            MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Archer), foe.Hero);
            if (i < 5)
                Check(quest[GameTag.QUEST_PROGRESS] == i + 1, $"after {i + 1} battlecry plays the progress is {quest[GameTag.QUEST_PROGRESS]}");
        }
        Check(player.SecretZone.Quest == null && player.GraveyardZone.Any(c => c.Card.Id == Id),
            "the sixth battlecry play completed the quest: it left the slot and went to the graveyard");
        Check(player.Hero.HeroPower.Card.Id == Heart, $"the reward replaced the Hero Power: {player.Hero.HeroPower.Card.Id}");
    }

    // 维尔纳尔之心：当回合战吼触发两次（精灵弓箭手在 3/2 迅猛龙身上打出 2 点），回合结束收走。
    private static void TheHeartPowerDoublesBattlecriesForTheTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Archer, Archer, Archer, Archer, Archer, Archer, Archer, Archer, Archer);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));

        var raptor = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Archer), raptor);
        Check(raptor.Damage == 1, $"without the reward a battlecry fires once: {raptor.Damage} damage");

        for (int i = 0; i < 5; i++)
        {
            MechanicProof.Mana(player, 1);
            MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Archer), foe.Hero);
        }
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Archer), foe.Hero);   // 第七张：任务在循环里已凑满，不再推进
        // 七张 1/1 的精灵弓箭手已占满战场（上限 7）：把它们清掉（各挨 1 点死），后面的两张战吼牌
        // （双触发的一张和过期的普通一张）才有打出位——打出的随从都落在战场，不腾位就是无牌可打。
        foreach (var spent in player.BoardZone.ToArray())
            MechanicProof.Damage(game, spent, 1);
        Check(player.BoardZone.Count == 0, "the spent archers made room: the board is clear");
        MechanicProof.Mana(player, 2);
        var raptor2 = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        // 装备中的英雄技能，Options 给的 HERO_POWER 任务不带 Source（HeroPowerTask.Any 的 heroPowerId=0），
        // 按来源找找不到；按类型取（执行的就是 Hero.HeroPower——上一段已断言换成维尔纳尔之心）。
        var use = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(use != null && game.Process(use), "the Heart of Vir'naal power was used");
        Check(player.ControllerAuraEffects[GameTag.EXTRA_BATTLECRIES_BASE] == 1,
            $"the enchantment is live: EXTRA_BATTLECRIES_BASE {player.ControllerAuraEffects[GameTag.EXTRA_BATTLECRIES_BASE]}");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Archer), raptor2);
        game.DeathProcessingAndAuraUpdate();
        Check(raptor2.Zone.Type == Zone.GRAVEYARD, $"the doubled battlecry killed the 3/2: {raptor2.Damage} damage");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.ControllerAuraEffects[GameTag.EXTRA_BATTLECRIES_BASE] == 0,
            "the one-turn enchantment expired at the turn end");
        var raptor3 = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Archer), raptor3);
        Check(raptor3.Zone == foe.BoardZone && raptor3.Damage == 1,
            $"a battlecry fires once again: {raptor3.Damage} damage on a live 3/2");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("corrupt-the-waters", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Corrupt the Waters was played in the smoke games");
        Console.WriteLine("  Corrupt the Waters was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
