using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 战争之骑士瑞文戴尔（NX2_034，dbf 86725）：6 费 6/6 的中立传说随从，亡灵。卡表文本「亡语：将其他3位骑士洗入你的牌库。」
    /// 规则出处（Hearthstone Wiki 的 Rivendare, Warrider 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Shuffle the other 3
    /// Horsemen into your deck.」；页面没有备注一节。补丁记录里的关键一条：「Patch 25.4.0.165029 (2023-02-14): Fixed a bug where
    /// the Rivendare Warrider tokens did not check whether they themselves have died when their Deathrattle triggered.」
    /// —— 三张骑士衍生牌各带「若你本局对战中四位骑士都死过，消灭敌方英雄」的亡语，检查含它自己（它自己死时亡语结算，
    /// 先把自己的「死过」记上再查四 bit）。瑞文戴尔本人的亡语是洗入其余三位，同时也记上自己死过。
    /// 「死过」记在玩家身上：一个标签四个 bit（私有标签 HorsemenDied，按卡位定 bit；死亡结算里 |=，复生/复活不死重记）。
    /// 瑞文戴尔是四位骑士里的一位；另外三位是衍生牌（瘟疫骑士 NX2_034t 吸血、死亡骑士 NX2_034t1 突袭、征讨骑士 NX2_034t2 嘲讽，
    /// 关键字都在各自定义里）。洗入走 Generic.ShuffleIntoDeck。
    /// </summary>
    internal static class RivendareWarrider
    {
        internal const int DbfId = 86725;
        // 私有标签：本局死过的骑士，一个 bit 一位（瑞文戴尔 1、瘟疫 2、死亡 4、征讨 8）。记在玩家身上。
        internal const GameTag HorsemenDied = (GameTag)34815;

        [LeagueCard("NX2_034", DbfId, Version = "1572f81129d2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    controller[HorsemenDied] |= 1;
                    foreach (string horseman in new[] { "NX2_034t", "NX2_034t1", "NX2_034t2" })
                        Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId(horseman)));
                })
            };
        }

        /// <summary>骑士衍生牌的亡语：记上自己死过；四位都死过就消灭敌方英雄（补丁说明里「含它自己」的那条）。</summary>
        private static ISimpleTask HorsemenDeathrattle(int myBit) => new CustomTask((game, controller, source, target, stack) => {
            controller[HorsemenDied] |= myBit;
            if ((controller[HorsemenDied] & 15) != 15) return;
            new DestroyTask(EntityType.OP_HERO).Process(game, controller, source, null, stack);
        });

        // 瘟疫骑士布雷迈克斯（NX2_034t，dbf 86727）：6 费 6/6，吸血在定义里；亡语见上。
        [LeagueCard("NX2_034t", 86727, Version = "693184f109ea")]
        internal static void ConfigureBlaumeux(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = HorsemenDeathrattle(2) };
        }

        // 死亡骑士科尔萨斯（NX2_034t1，dbf 86728）：6 费 6/6，突袭在定义里；亡语见上。
        [LeagueCard("NX2_034t1", 86728, Version = "09dacedc55d4")]
        internal static void ConfigureKorthazz(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = HorsemenDeathrattle(4) };
        }

        // 征讨骑士泽利克（NX2_034t2，dbf 86729）：6 费 6/6，嘲讽在定义里；亡语见上。
        [LeagueCard("NX2_034t2", 86729, Version = "ff2430258cd4")]
        internal static void ConfigureZeliek(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = HorsemenDeathrattle(8) };
        }
    }
}
