using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 号令元素（SW_031，引擎文件 Sets/League/SW_031.cs）：1 费萨满传说任务线，三段：
//   SW_031 号令元素（三张过载牌 → 解锁过载法力水晶）→ SW_031t 搬移磐石（三张 → 召唤 3/3 嘲讽元素）→
//   SW_031t2 驯服火焰（两张 → 风暴召唤者布鲁坎进手牌）。
// 一组断言：有行为、卡表数值（任务/任务线）、过载牌推进而非过载牌不推进、第一段完成当场解锁
// （欠的过载清零）且第二段直接进任务位、第二段完成召唤活体土石且第三段进任务位、第三段完成布鲁坎进手牌、
// 布鲁坎的战吼把「法术施放两次」挂给玩家（火球打一次掉两次的血）、任务位清空、冒烟。
// 任务线的读法：登记过 QuestDefinition 的现代任务挂在 SecretZone.ModernQuests（SecretZone.Add 单独收，
// LeagueWarlockProof 的恶魔之种同一条注释），经典任务槽 SecretZone.Quest 不收它们。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CommandTheElementsProof
{
    private const string Id = "SW_031", Stage2 = "SW_031t", Stage3 = "SW_031t2";
    private const string Brukan = "SW_031t7", Enchant = "SW_031t7e", Elemental = "SW_031t8";
    private const string Bloom = "SCH_427";   // 闪电绽放（SCH_427）：0 费，过载（2）
    private const string Fireball = "CS2_029";

    [GroupProof("card-SW_031")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Stage2, Stage3, Brukan, Enchant, Elemental);
        Numbers();
        OverloadPlaysCompleteAndUnlock();
        NonOverloadPlaysDoNotCount();
        BrukanMakesSpellsCastTwice();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Class == CardClass.SHAMAN
            && card.Rarity == Rarity.LEGENDARY,
            $"Command the Elements is a 1 mana Shaman legendary questline: {card.Cost} mana");
        Check(card[GameTag.QUEST] == 1 && card[(GameTag)1725] == 1 && card[(GameTag)1192] == 1,
            $"it is a questline: quest {card[GameTag.QUEST]}, line {card[(GameTag)1725]}, side marker {card[(GameTag)1192]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("<b>", "").Replace("</b>", "").Replace("[x]", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Questline: Play 3 cards with Overload.") && text.Contains("Unlock your Overloaded Mana Crystals."),
            $"its text: {text}");

        var stage2 = Cards.FromId(Stage2);
        var stage3 = Cards.FromId(Stage3);
        Check(stage2.IsQuest && stage3.IsQuest, "both later stages carry the QUEST tag from their rows");
        Check(stage2.Text.Contains("Play 3 cards") && stage2.Text.Contains("3/3") && stage2.Text.Contains("Elemental"),
            $"Stir the Stones text: {stage2.Text.Replace("\n", " ")}");
        Check(stage3.Text.Contains("Play 2 cards") && stage3.Text.Contains("Stormcaller"),
            $"Tame the Flames text: {stage3.Text.Replace("\n", " ")}");
        var brukan = Cards.FromId(Brukan);
        Check(brukan.Type == CardType.MINION && brukan.Cost == 5 && brukan[GameTag.ATK] == 7
            && brukan[GameTag.HEALTH] == 7 && brukan[GameTag.BATTLECRY] == 1,
            $"Stormcaller Bru'kan is a 5 mana 7/7 with a Battlecry: {brukan.Cost} mana, {brukan[GameTag.ATK]}/{brukan[GameTag.HEALTH]}");
        Check(brukan.Text.Contains("Battlecry") && brukan.Text.Contains("cast twice"), $"its text: {brukan.Text.Replace("\n", " ")}");
        var elemental = Cards.FromId(Elemental);
        Check(elemental.Type == CardType.MINION && elemental.Cost == 3 && elemental[GameTag.ATK] == 3
            && elemental[GameTag.HEALTH] == 3 && elemental[GameTag.TAUNT] == 1
            && elemental[GameTag.CARDRACE] == (int)Race.ELEMENTAL,
            "Living Earth is the 3 mana 3/3 Elemental with Taunt");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("cast twice"),
            "Stormcaller is the cast-twice player-effect enchantment");
    }

    // 整条线走一遍：三张过载牌完成第一段（当场解锁，欠的清零），第二段直接进任务位；
    //再三张完成第二段（活体土石落地），第三段进任务位；再两张完成第三段，布鲁坎进手牌。
    private static void OverloadPlaysCompleteAndUnlock()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Bloom, Bloom, Bloom, Bloom, Bloom, Bloom, Bloom, Bloom);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var quest = QuestIn(player, Id);
        Check(quest != null && quest[GameTag.QUEST_PROGRESS_TOTAL] == 3,
            "the questline sits in the quest slot with progress total 3");
        Check(quest[GameTag.QUEST_PROGRESS] == 0, "the questline starts at 0");

        // 第一段：三张过载牌。先压住两张绽放的过载，第三张的完成当场解锁。
        player.OverloadOwed = 4;                       // 预先欠 4：解锁必须把欠的清掉
        for (int i = 0; i < 3; i++)
        {
            MechanicProof.Mana(player, 0);             // 闪电绽放 0 费
            MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Bloom));
            Check(quest[GameTag.QUEST_PROGRESS] == Math.Min(i + 1, 3),
                $"after {i + 1} overload plays the progress is {quest[GameTag.QUEST_PROGRESS]}");
        }
        Check(player.OverloadOwed == 2 && player.OverloadLocked == 0,
            $"the unlock cleared the owed 4, the completing bloom's own overload (2) lands after it: owed {player.OverloadOwed}");
        Check(player.GraveyardZone.Any(c => c.Card.Id == Id), "the finished first stage went to the graveyard");
        var stageTwo = QuestIn(player, Stage2);
        Check(stageTwo != null && stageTwo.Zone == player.SecretZone,
            "Stir the Stones took the quest slot without cost or hand detour");

        // 第二段：再三张过载牌，活体土石落地，第三段进任务位。
        for (int i = 0; i < 3; i++)
        {
            MechanicProof.Mana(player, 0);
            MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Bloom));
        }
        Check(stageTwo.Zone == player.GraveyardZone, "the finished second stage went to the graveyard");
        var elemental = player.BoardZone.FirstOrDefault(m => m.Card.Id == Elemental);
        Check(elemental != null && elemental.AttackDamage == 3 && elemental.Health == 3 && elemental.HasTaunt
            && elemental.IsRace(Race.ELEMENTAL) && elemental.Controller == player,
            "the reward summoned a 3/3 Taunt Elemental for the quest owner");
        var stageThree = QuestIn(player, Stage3);
        Check(stageThree != null, "Tame the Flames took the quest slot");

        // 第三段：两张过载牌，布鲁坎进手牌。
        for (int i = 0; i < 2; i++)
        {
            MechanicProof.Mana(player, 0);
            MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Bloom));
        }
        Check(stageThree.Zone == player.GraveyardZone, "the finished third stage went to the graveyard");
        Check(player.SecretZone.ModernQuests.Count == 0, "the quest slot is empty after the line");
        Check(player.HandZone.Any(c => c.Card.Id == Brukan), "the reward Stormcaller Bru'kan entered the hand");
    }

    // 非过载牌不推进。
    private static void NonOverloadPlaysDoNotCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var quest = QuestIn(player, Id);
        MechanicProof.Mana(player, 0);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(quest.Zone == player.SecretZone && quest[GameTag.QUEST_PROGRESS] == 0,
            $"a Wisp play did not advance the questline: progress {quest[GameTag.QUEST_PROGRESS]}");
    }

    // 任务线（登记过 QuestDefinition 的现代任务）挂在 SecretZone.ModernQuests，
    // 不走经典任务槽 SecretZone.Quest（恶魔之种/一决胜负的 proof 同一条读法）。
    private static Spell QuestIn(Controller player, string id) =>
        player.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == id);

    // 布鲁坎：战吼把「施放两次」挂给玩家，本局有效——火球对一个随从打一次掉两次的血；
    // 布鲁坎死了加成还在。
    private static void BrukanMakesSpellsCastTwice()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Brukan, Fireball);
        MechanicProof.Mana(player, 10);
        var minion = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);   // 6/7
        MechanicProof.Play(player, MechanicProof.InHand(player, Brukan));
        var brukan = player.BoardZone.Single(m => m.Card.Id == Brukan);
        Check(brukan.AttackDamage == 7 && brukan.Health == 7, "Bru'kan is on the board as a 7/7");
        Check(player.AppliedEnchantments.Any(e => e.Card.Id == Enchant),
            "the battlecry attached the cast-twice effect to its owner");

        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), minion);
        Check(minion.Damage == 12, $"the Fireball cast twice: {minion.Damage} damage on the 6/7");

        MechanicProof.Damage(game, brukan, 7);         // 布鲁坎死掉
        Check(brukan.Zone.Type == Zone.GRAVEYARD && player.AppliedEnchantments.Any(e => e.Card.Id == Enchant),
            "the cast-twice effect outlives Bru'kan");
        MechanicProof.Mana(player, 10);
        var minion2 = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Fireball);
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), minion2);
        Check(minion2.Damage == 12, "spells still cast twice after Bru'kan is gone");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("command-the-elements", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Command the Elements was played in the smoke games");
        Console.WriteLine("  Command the Elements was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
