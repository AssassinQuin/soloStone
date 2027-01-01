using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 锯齿骨刺（REV_939）：「对一个随从造成 $3 点伤害。如果该随从死亡，在本回合中，你的下一张牌法力值消耗减少（2）点。」
    /// $3：吃法术强度，目标必须是随从。伤害结算完目标已经致死，就给施法者挂上附魔 REV_939e，减费的那一段在附魔上。
    /// </summary>
    internal static partial class SerratedBoneSpike
    {
        internal const int DbfId = 77557;
     // REV_939e
        private const string SerratedId = "REV_939e";
    }
}
