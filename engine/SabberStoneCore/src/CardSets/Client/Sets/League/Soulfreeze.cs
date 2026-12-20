using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灵魂冻结（DEEP_032，dbf 102724）：「冻结一个随从及其相邻随从，对你的英雄造成等同于所冻结
    /// 随从数量的伤害。」目标随从加两邻（引擎现成的 IncludeAdjacentTask；相邻只数可互动的随从）；
    /// 冻结后数这一组里真的被冻上的（免疫一类的挡得住），一只对自己的英雄打 1 点（不吃法强——
    /// 伤害量是随从数，不是面值）。
    /// </summary>
    internal static class Soulfreeze
    {
        internal const int DbfId = 102724;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 452629e25762）。
        [LeagueCard("DEEP_032", 102724, Version = "452629e25762")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new IncludeAdjacentTask(EntityType.TARGET, true),
                ComplexTask.Freeze(EntityType.STACK),
                new CustomTask((g, c, s, t, k) => {
                    int frozen = k.Playables?.Count(p => p is Minion m && m.IsFrozen) ?? 0;
                    if (frozen > 0) new DamageTask(frozen, EntityType.HERO).Process(g, c, s, null, k);
                })) };
        }
    }
}
