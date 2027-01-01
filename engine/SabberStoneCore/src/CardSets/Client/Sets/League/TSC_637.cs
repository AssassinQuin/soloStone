// 间歇热泉（TSC_637）单卡行为文件：2 点伤害加探底。
// 挂钩点：LeagueCardAttribute 自动登记；探底走 DredgeRules 的挂起选择。
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 间歇热泉（TSC_637）：「对一个目标造成 $2 点伤害。探底。」卡表文本只说「对一个目标」，
    /// 随从和英雄都行（真局里打过英雄；REQ_TARGET_TO_PLAY 保留指向需求，不设随从限定）。
    /// 探底走引擎的 DredgeRules（看牌库底三张选一张放到牌库顶）。
    /// </summary>
    internal static class ScaldingGeyser
    {
        internal const int DbfId = 72508;

        [LeagueCard("TSC_637", 72508, Version = "ee96c751df96")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            // 探底是挂起选择（continuation-aware），照照亮 TSC_210 的写法走 DecisionSpellTask 配方；
            // 末尾把致死的死亡当场结清（这条链打完才算，别拖到出牌块外面）。
            card.Power = new Power {
                PowerTask = new DecisionSpellTask("league/tsc-637/v1",
                    new DamageTask(2, EntityType.TARGET, true),
                    DredgeRules.Choose(),
                    DredgeRules.PutOnTop(),
                    new CustomTask((g, c, s, t, stack) => g.DeathProcessingAndAuraUpdate()))
            };
        }
    }
}
