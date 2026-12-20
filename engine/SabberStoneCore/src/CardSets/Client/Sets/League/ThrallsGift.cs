using SabberStoneCore.Enums;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 萨尔的礼物（GIFT_06，CORE_GIFT_06 是核心版，同一份行为）：「发现一张临时的闪电风暴、妖术或嗜血。」
    /// 三张固定卡走 DiscoverThenContinueTask 的固定选项：闪电风暴 EX1_259、妖术 EX1_246、嗜血 CS2_046
    /// （卡牌 ID 按卡表核对；引擎里三张都有定义和上游行为，妖术的蛙是自带文件里的私有卡 hexfrog），
    /// 选中的进手牌。
    /// 近似：「临时牌」回合结束时消失，引擎没有手牌限时机制，这里给的是正牌（不消失）。已记入报告。
    /// </summary>
    internal static class ThrallsGift
    {
        internal const int DbfId = 103659;
        internal const int CoreDbfId = 110085;

        // 挂起配方键一张卡一个（同一配方登记两次整张卡表起不来），行为一样。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 be3a30349a17）。
        [LeagueCard("GIFT_06", 103659, Version = "be3a30349a17")]
        internal static void Configure(Card card) => Configure(card, "league/gift-06/v1");
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 be3a30349a17）。
        [LeagueCard("CORE_GIFT_06", 110085, Version = "be3a30349a17")]
        internal static void ConfigureCore(Card card) => Configure(card, "league/core-gift-06/v1");

        private static void Configure(Card card, string recipeKey)
        {
            card.Implemented = true;
            // 核心版在联赛定义里降为不可收集：两张是同一张卡的两个版本（引擎按英文名+类型算同一身份），
            // 都实现后随机池会加进两个同身份的成员，league-pool 的检查过不去；池里留本体 GIFT_06 一个成员，
            // 核心版的牌表照常用（行为一样，入牌表不受可收集标记影响）。
            if (card.AssetId == CoreDbfId) card.Tags[GameTag.COLLECTIBLE] = 0;
            card.Power = new Power {
                PowerTask = new DecisionSpellTask(recipeKey,
                    // 卡面说「发现」（固定的三张也是发现）：选择按发现记，答完发「在你发现一张牌后」
                    // （league-discover-event 的扫描核对；Discover 页 Notes：玩家必须从给的牌里选一张）。
                    new DiscoverThenContinueTask(DiscoverRealRules.PrepareDiscover, "EX1_259", "EX1_246", "CS2_046"),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen != null && chosen.Zone == c.SetasideZone)
                            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                    }))
            };
        }
    }
}
