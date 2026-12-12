using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 脱困古神尤格-萨隆（YOG_516，dbf 101033）：9 费 7/5 中立传说泰坦。「泰坦。随从用了泰坦技能之后，施放两个随机
    /// 法术。」泰坦本身（三个技能怎么用）在 Actions/TitanRules；「随从用了泰坦技能之后」的钩子也在那里
    /// （TitanRules.AfterAbility），这里只写他的三个技能牌各做什么。
    /// 规则出处（Hearthstone Wiki 的 Yogg-Saron, Unleashed 页，2026-12-12 查）：卡面「After this uses an ability, cast
    /// two random spells.」（2023-10-26 起的现行文本）；全标签 CLASS=12 COST=9 ATK=7 HEALTH=5 TITAN=1；页面列的
    /// 机制有 Cast spell、Force attack、Take control。随机施放照命运守望者尤格-萨隆（YoggsaronMasterOfFate）神秘魔盒
    /// 的写法用引擎自己的随机施放任务（CastRandomSpellTask）：从本局随机池里挑有行为的法术（必须有目标的法术自选
    /// 合法目标，没有合法目标就落空——简报里 LeagueMageCasts.Cast 要挡的空目标施放它自己就挡了）、它顺手答掉法术
    /// 自己挂起的选择；施法者是尤格的控制者（来源传尤格自己）。
    /// 「诱引狂乱」的强制攻击照狂乱（Hysteria）、挑衅（Provoke）的写法：AttackTask 以攻击者为来源——引擎的强制战斗
    /// 不花攻击次数（AttackPhase 的 forcedAttack 分支），Wiki「A Titan that is forced to attack will perform minion
    /// combat」是引擎自己的规则，不用这里再写。
    /// 「触须攒聚」往手里填的是混乱触须（YOG_514）——它注册在引擎自带的 THE_LOST_CITY/ChaoticTendril.cs 里、连
    /// 「改良未来的混乱触须」一起有行为，这里只照「钱袋」（Bag of Coins，DungeonRunActiveTreasures）的写法往手里填，
    /// 不再登记它。
    /// </summary>
    internal static class YoggSaronUnleashed
    {
        internal const string Reign = "YOG_516t";
        internal const string Insanity = "YOG_516t2";
        internal const string Swarm = "YOG_516t3";
        internal const string Tendril = "YOG_514";

        [LeagueCard("YOG_516", 101033, Version = "bfbe562be8b9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { Reign, Insanity, Swarm };
            // 「随从用了泰坦技能之后，施放两个随机法术」：挂在技能之后的触发上，一个随机施放任务放两次
            // （神秘魔盒的写法；对局结束了就不再放）。
            card.Power = new Power { Trigger = TitanRules.AfterAbility(new CustomTask((g, c, s, t, k) => {
                var task = new CastRandomSpellTask();
                for (int i = 0; i < 2 && g.State != State.COMPLETE; i++)
                    task.Process(g, c, s, null, k);
            })) };
        }

        // 混沌统治（YOG_516t，dbf 101035）：「获得一个敌方随从的控制权。」引擎自己的控制路径（ControlTask，照
        // 冒牌上帝卡扎库斯、骗子葛拉克朗的写法）。
        [LeagueCard("YOG_516t", 101035, Version = "a9d7b5f57729")]
        internal static void ConfigureReign(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });
            card.Power = new Power { PowerTask = new ControlTask(EntityType.TARGET) };
        }

        // 诱引狂乱（YOG_516t2，dbf 101036）：「强制每个敌方随从攻击一个随机的敌方随从。」照狂乱的强制攻击写法：
        // 逐个随从（先拍快照，死在半路的跳过）从我这边随机挑一个防守者，AttackTask 结算；我这边没有随从就没有
        // 可攻击的，什么都不发生。被强制的尤格类泰坦照普通随从打这一架（引擎的强制战斗不花它的动作数）。
        [LeagueCard("YOG_516t2", 101036, Version = "b6d9e9afc2ff")]
        internal static void ConfigureInsanity(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                foreach (var enemy in c.Opponent.BoardZone.Interactable.ToArray())
                {
                    if (enemy.Zone != c.Opponent.BoardZone || enemy.IsDead) continue;
                    var defenders = c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                    if (defenders.Length == 0) return;
                    var defender = defenders[g.Random.Next(defenders.Length)];
                    g.OnRandomHappened(true);
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, enemy.Controller, enemy, defender, k);
                }
            }) };
        }

        // 触须攒聚（YOG_516t3，dbf 101037）：「用 1/1 的混乱触须填满你的手牌。」钱袋的写法：手牌满就停。
        // 触须自己的战吼（施放一个随机法术、改良未来的触须）在它自己的行为里（ChaoticTendril）。
        [LeagueCard("YOG_516t3", 101037, Version = "e82fe0fb3e54")]
        internal static void ConfigureSwarm(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                while (!c.HandZone.IsFull && g.State != State.COMPLETE)
                    if (!Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(Tendril)))) break;
            }) };
        }
    }
}
