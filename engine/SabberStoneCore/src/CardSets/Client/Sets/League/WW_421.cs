using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 帮派头领普德（WW_421，dbf 101555）：6 费 6/7 中立传说随从。卡表文本「战吼：复活你的食人魔帮众，使其获得风怒。」
    /// 规则出处（Hearthstone Wiki 的 Kingpin Pud 页 article_notes）：「Kingpin Pud can resurrect any of the three
    /// minions with "Ogre-Gang" in their name. Additionally, as an "easter egg", Boulderfist Ogre can also be
    /// resurrected if it died for the player that game.」——「食人魔帮众」不是按种族判，是按卡判：食人魔帮歹徒
    /// （WW_418，dbf 101549）、食人魔帮骑手（WW_419，dbf 101550）、食人魔帮王牌（WW_420，dbf 101551）
    /// 三张帮众，加上彩蛋石拳食人魔（CS2_200，dbf 1686）。全按卡表 AssetId 过滤，按名匹配不作。
    /// 本局对战里死过的友方候选全部复活（每次死亡算一个候选；对局历史事实，ComplexTask.SummonRecordedDeath：
    /// 实体还在墓地里就带着死时状态复活，不在了按死时的定义建）。战场满了停手，剩下的不复活也不给风怒
    /// （挖矿伤亡的坑：裸召唤不查满场）。风怒走 GDB_321 的 ApplyEffectTask + Effects.Windfury（SET 写关键字，
    /// 召唤出来的新实体上裸写，出场疲惫照旧）；沉默收不走这份没有附魔实体的关键字，按卡面「获得风怒」为永久，声明为读法。
    /// WW_418/419/420 此刻不在引擎卡表（见交付报告），名单里留行：它们进了表这张卡不用改。
    /// </summary>
    internal static class KingpinPud
    {
        /// <summary>可复活的「食人魔帮众」：帮歹徒 101549、帮骑手 101550、帮王牌 101551、石拳食人魔（彩蛋）1686。</summary>
        internal static readonly int[] GangDbfIds = { 101549, 101550, 101551, 1686 };

        [LeagueCard("WW_421", 101555, Version = "dfc93ff6f8dd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.Power = new Power { PowerTask = new CustomTask(ResurrectGang) };
        }

        private static void ResurrectGang(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var deaths = game.HistoryFacts.Query.FriendlyDeaths(controller.Id)
                .Where(death => GangDbfIds.Contains(death.Definition.ReadDefinition().AssetId)).ToArray();
            var summoned = new List<IPlayable>();
            foreach (var death in deaths)
            {
                if (controller.BoardZone.IsFull) break;
                summoned.Add(ComplexTask.SummonRecordedDeath(controller, source, death));
            }
            if (summoned.Count > 0)
                new ApplyEffectTask(EntityType.STACK, Effects.Windfury)
                    .Process(game, controller, source, target, new TaskStack { Playables = summoned });
        }
    }
}
