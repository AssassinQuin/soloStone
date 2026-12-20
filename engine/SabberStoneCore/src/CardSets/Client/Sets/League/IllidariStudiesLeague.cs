using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 伊利达雷研习（YOP_001，dbf 61939）：暗月马戏团的流放研习，与核心版的 CORE_YOP_001 同文本同行为。
    /// 行为照搬核心版（Sets/CORE/DemonHunter/IllidariStudies），但挂起发现的配方键各用各的——
    /// 配方键是全局登记、一次一份，两张卡共用一个键会把卡表起不来（Duplicate effect recipe）。
    /// 「发现一张流放牌。你的下一张流放牌法力值消耗减少（1）点。」发现的牌进手，玩家效果附魔
    /// YOP_001e（复用核心版登记的那张：手牌流放牌费用 -1 光环，打出流放牌时移除）挂给玩家。
    /// </summary>
    internal static class IllidariStudiesLeague
    {
        internal const int DbfId = 61939;

        /// <summary>发现选择的挂起配方键，模块名带版本（与核心版分开）。</summary>
        private const string RecipeKey = "league/yop-001/v1";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5245bba1de1a）。
        [LeagueCard("YOP_001", 61939, Version = "5245bba1de1a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                // 流放牌池按核心版的配方号声明（OfflinePoolDeclaration "CORE_YOP_001"），照用它。
                new DiscoverThenContinueTask(CoreCostPools.Outcast(), recipeDbfId: IllidariStudies.DbfId),
                new CustomTask((g, c, s, t, stack) => {
                    foreach (var chosen in stack.Playables)
                    {
                        Generic.RemoveFromZone(c, chosen);
                        Generic.AddHandPhase(c, chosen);
                    }
                    stack.Playables.Clear();
                }),
                new AddEnchantmentTask("YOP_001e", EntityType.CONTROLLER)) };
        }
    }
}
