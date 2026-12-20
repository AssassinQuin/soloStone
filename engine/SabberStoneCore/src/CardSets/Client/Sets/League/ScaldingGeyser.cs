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
    /// 间歇热泉（TSC_637）：「对一个随从造成 $2 点伤害。探底。」卡表文本没写打谁；
    /// 真实游戏（Voyage to the Sunken City）指定一个随从（hearthstone.wiki.gg 的 Scalding Geyser 词条）。
    /// 探底走引擎的 DredgeRules（看牌库底三张选一张放到牌库顶）。
    /// </summary>
    internal static class ScaldingGeyser
    {
        internal const int DbfId = 72508;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9134f69645c9）。
        [LeagueCard("TSC_637", 72508, Version = "9134f69645c9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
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
