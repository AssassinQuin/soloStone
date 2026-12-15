using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 旅行社职员（VAC_438，dbf 107928）：2 费 2/2 的中立海盗随从。卡表文本「战吼：发现一张任意职业的
    /// 地标牌。」英文「Battlecry: Discover a location from any class.」
    /// 规则出处（Hearthstone Wiki 的 Travel Agent 页，2026-12-15 下载原页读过）：卡面即全部，补丁记录只有
    /// 30.0.0.203120（2024-07-16）「Added.」，页面没有备注一节；完整标签 CLASS=12（NEUTRAL）
    /// BATTLECRY=1 DISCOVER=1 CARDRACE=23（PIRATE）；页面写的发现池是「Location cards」。
    /// 离线池按内联 filter（type LOCATION）：「任意职业」是卡面写明的加宽，所以 classMode 用 Any
    /// （OfflinePoolFilter.Discover() 工厂是 ControllerAndNeutral——职业+中立，那是普通发现的口径，
    /// 不是这张的）。池子声明 [OfflinePool] 写在本文件（B14H4EmeraldPools 同一条路，按属性扫描注册；
    /// CoreCostPools.cs 不用加行——同一张卡声明两份会抛 Duplicate offline pool declaration）。
    /// 池里只收可收集且已实现的卡，池子大小随实现数涨（报告点过名）。发现走 DecisionBattlecryTask +
    /// 池子形态的 DiscoverThenContinueTask，收尾同自然研习 SCH_333：选中的那张从搁置区进手牌。
    /// </summary>
    internal static class TravelAgent
    {
        internal const int DbfId = 107928;

        /// <summary>发现选择的挂起配方键（全局登记、一次一份）。</summary>
        private const string RecipeKey = "league/vac-438/v1";

        /// <summary>「任意职业的地标」池：classMode Any（卡面写明的加宽），只按类型过滤。</summary>
        internal static OfflinePoolFilter AnyClassLocation() => new OfflinePoolFilter(type: CardType.LOCATION);

        [LeagueCard("VAC_438", DbfId, Version = "cec75bd341ba")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask(RecipeKey,
                new DiscoverThenContinueTask(AnyClassLocation(), recipeDbfId: DbfId),
                new CustomTask((g, c, s, t, stack) => {
                    foreach (var chosen in stack.Playables)
                    {
                        Generic.RemoveFromZone(c, chosen);
                        Generic.AddHandPhase(c, chosen);
                    }
                    stack.Playables.Clear();
                })) };
        }

        // 离线池声明：VAC_438 印的是中立（CLASS=12），ClassDomain 按约定填 NEUTRAL——引擎内部把
        // NEUTRAL 展开成全部可玩职业（PoolRequirement.Classes），正好是「任意职业」。
        [OfflinePool("VAC_438", DbfId)]
        internal static PoolRequirement[] LocationPools() => new[] {
            new PoolRequirement("any-class-location", AnyClassLocation(), new[] { "NEUTRAL" })
        };
    }
}
