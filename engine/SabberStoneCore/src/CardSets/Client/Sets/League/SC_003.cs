using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class KerriganQueenOfBlades
    {

        /// <summary>
        /// 巢群虫后（SC_003，dbf 112834）：3 费 2/5 的可收集多职业普通随从，异虫。卡表文本「在你的回合结束时，获取一张可以变形成为随机异虫随从的幼虫。」
        /// （Hearthstone Wiki 的 Hive Queen 页，2026-12-13 下载原页读过；31.6.0，2025-02-18
        /// 由 Brood Queen 改名 Hive Queen）。回合结束只认拥有者的：TriggerType.TURN_END 不带 EitherTurn 时只在对局者的
        /// 回合结束发（Triggers/Trigger.cs 的 Validate）。负责人那一局里两只巢群虫后在拥有者回合结束各给了一只幼虫，对手的
        /// 回合结束不给。
        /// </summary>
        [LeagueCard("SC_003", 112834, Version = "d8965b98a637")]
        internal static void ConfigureHiveQueen(Card card)
        {
            card.Implemented = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new AddCardTo(Larva, EntityType.HAND) } };
        }
    }
}
