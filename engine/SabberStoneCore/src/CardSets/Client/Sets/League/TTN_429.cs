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
    /// 阿曼苏尔（TTN_429，dbf 97103）：7 费 3/10 牧师传说泰坦。「泰坦。随从用了泰坦技能之后，从任意职业发现一张
    /// 传说随从。」泰坦本身（三个技能怎么用）在 Actions/TitanRules；「随从用了泰坦技能之后」的钩子也在那里
    /// （TitanRules.AfterAbility），这里只写他的三个技能牌各做什么。
    /// 规则出处（Hearthstone Wiki 的 Aman'Thul 页，2026-12-12 查）：卡面「After this uses an ability, Discover any
    /// Legendary minion from any class」（2025-02-18 起的现行文本）；全标签 CLASS=6 COST=7 ATK=3 HEALTH=10
    /// TITAN=1（定义行里没有 DISCOVER 标签，发现写在卡面上）；页面列的机制有 Copy、Discover、Remove from game、Summon。发现用引擎发现任务的
    /// Criteria 构造（CardType.MINION + RARITY=LEGENDARY，不限职业）——现成的 DiscoverType.LEGENDARY_MINIONS
    /// 的选项动作是「召唤」（那是寻宝宝藏王冠的效果），阿曼苏尔发现的进手牌，选项动作要 HAND；池子里有行为的
    /// 传说随从有几张算几张，池子的大小在 proof 里打印。
    /// 扫出历史按场上实体选择，第二个目标先于技能后的传说发现结算。
    /// </summary>
    internal static partial class AmanThul
    {
        internal const string Stars = "TTN_429t";
        internal const string Strike = "TTN_429t2";
        internal const string Heroes = "TTN_429t3";
        // 众神之父的威能（TTN_429e，+2/+2）注册在幕后写生人（TitanographerOsk）的文件里——用它的卡牌，不在这里再登记。
        internal const string Power = "TTN_429e";

        [LeagueCard("TTN_429", 97103, Version = "6432826316fa")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { Stars, Strike, Heroes };
            // 「随从用了泰坦技能之后，从任意职业发现一张传说随从」：挂在技能之后的触发上；发现照上面的读法
            // （Criteria 构造、发现的进手牌）。
            card.Power = new Power {
                Trigger = TitanRules.AfterAbility(new DiscoverTask(CardType.MINION, CardClass.INVALID,
                    (GameTag.RARITY, RelaSign.EQ, (int)Rarity.LEGENDARY), ChoiceAction.HAND))
            };
        }
    }
}
