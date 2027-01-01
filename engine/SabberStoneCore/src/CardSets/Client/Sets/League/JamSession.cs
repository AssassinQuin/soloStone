using System.Collections.Generic;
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
    /// 即兴演奏（JAM_013，dbf 96628）：2 费法术。「使一个友方随从获得+3/+3。对所有其他随从造成$1点伤害。过载：（1）」
    /// 先给目标挂附魔 JAM_013e（+3/+3），再给场上其余所有随从（两边的都算，目标除外）造成 1 点
    /// 伤害，伤害吃法强（EffectContext.Damage 的 spellDamage），死亡的统一在出牌流程里结算；
    /// 过载（1）由出牌流程按卡表的 OVERLOAD 标签自动结算，卡里不用另写。
    /// </summary>
    internal static partial class JamSession
    {
        internal const int DbfId = 96628;
        internal const int EnchantDbfId = 102169;
        internal const string EnchantId = "JAM_013e";
    }
}
