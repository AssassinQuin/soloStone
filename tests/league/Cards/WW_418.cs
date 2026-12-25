using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 食人魔帮歹徒（WW_418，引擎文件 Sets/League/WW_418.cs）的逐卡证明：卡表数值、卡面文本、
// Forgetful 关键词在卡表、攻击触发装上了；「打错敌人」的每个分支按 24 个固定种子各开一局钉住——
// 每局断言恰中一个分支、乱数恰好掷一次（没掷就是触发没装上），跨局断言照常攻击和改打都出现过。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class OgreGangOutlawProof
{
    private const string Id = "WW_418";
    private const int Seeds = 24;

    [GroupProof("card-WW_418")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        AttacksTheWrongEnemy();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON,
            $"Ogre-Gang Outlaw is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.FORGETFUL] == 1,
            "the table row carries Rush and the Forgetful keyword");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Rush 50% chance to attack the wrong enemy."), $"its text: {text}");
        Check(KingpinPud.GangDbfIds.Contains(101549),
            "the gang list of Kingpin Pud (WW_421) includes this Outlaw");
    }

    // 固定种子、不洗牌、狂野联赛对局（LeagueCardsProof.NewGame 的形状，种子可换着跑）。
    private static Game NewGame(int seed)
    {
        var game = new Game(new GameConfig {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1Deck = MechanicProof.Deck(MechanicProof.Taunt), Player2Deck = MechanicProof.Deck(MechanicProof.Taunt) });
        game.StartGame();   // 不 Start 的 game 没有 STEP 标签，SetHand 的 OnHandEntry 直接炸（2026-12-25 批次②实测）
        return game;
    }

    // 对面摆嘲讽（CS2_179，3/5）和小精灵（1/1）：只能打嘲讽，Forgetful 把这 4 点随机改到
    // 嘲讽（照常，50%）、敌方英雄或小精灵（各 25%）。分支账目：照常=嘲讽掉 4、歹徒挨 3；
    // 改打英雄=英雄掉 4、无人反击；改打小精灵=小精灵死、歹徒挨 1。
    private static void AttacksTheWrongEnemy()
    {
        int kept = 0, redirected = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var game = NewGame(seed);
            var (player, foe) = (game.Player1, game.Player2);
            var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
            var wisp = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
            LeagueCardsProof.Summon(player, MechanicProof.Wisp);      // 己方小精灵垫场，挨打的永远是对面
            MechanicProof.Mana(player, 10);
            MechanicProof.SetHand(player, Id);
            MechanicProof.Play(player, MechanicProof.InHand(player, Id));
            var outlaw = player.BoardZone.Single(m => m.Card.Id == Id);
            Check(outlaw.ActivatedTrigger?.Type == SabberStoneCore.Enums.TriggerType.ATTACK,
                "the Forgetful attack trigger is installed");
            var attack = MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, outlaw, taunt);
            Check(attack != null, "the attack on the taunt is offered");
            long before = game.Random.DrawCount;
            Check(game.Process(attack), "the attack is accepted");
            long rolls = game.Random.DrawCount - before;

            bool keptHit = taunt.Health == 1 && outlaw.Health == 1 && wisp.Zone.Type == Zone.PLAY && foe.Hero.Health == 30;
            bool toHero = foe.Hero.Health == 26 && taunt.Health == 5 && outlaw.Health == 4 && wisp.Zone.Type == Zone.PLAY;
            bool toWisp = wisp.Zone.Type == Zone.GRAVEYARD && taunt.Health == 5 && outlaw.Health == 3 && foe.Hero.Health == 30;
            Check(keptHit || toHero || toWisp, $"seed {seed}: the 4 damage landed on exactly one enemy: "
                + $"taunt {taunt.Health}, wisp {(wisp.Zone.Type == Zone.GRAVEYARD ? "dead" : "alive")}, "
                + $"hero {foe.Hero.Health}, outlaw {outlaw.Health}");
            Check(rolls == (keptHit ? 1 : 2), $"seed {seed}: the Forgetful roll drew {rolls} times (1 keep, 2 redirect)");
            if (keptHit) kept++; else redirected++;
        }
        Check(kept > 0 && redirected > 0,
            $"across {Seeds} seeds both paths occur: {kept} kept the target, {redirected} attacked the wrong enemy");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ogre-gang-outlaw", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ogre-Gang Outlaw was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
