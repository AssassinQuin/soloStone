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
    /// 安插证据（REV_313，dbf 77654）：1 费德鲁伊自然法术。卡表文本「发现一张法术牌。在本回合中，
    /// 其法力值消耗减少（2）点。」英文「Discover a spell. It costs (2) less this turn.」
    /// 规则出处（Hearthstone Wiki 的 Planted Evidence 页，2026-12-15 下载原页读过）：卡面即全部，补丁记录
    /// 只有 24.0.0.145077（2022-07-26）「Added.」，页面没有备注一节；完整标签 DISCOVER=1 SPELL_SCHOOL=4；
    /// Wiki mechanics 是 Decrement cost / Discover / Generate，Wiki tags 是 Spell-generating / This turn；
    /// 页面写的发现池是「Discovered Spell cards」。
    /// 「其」是被发现的那张法术：减费挂在被发现的牌上，是「本回合中」的一次性效果（TAG_ONE_TURN_EFFECT；
    /// 卡表 REV_313e 行自带 338=1，回合结束引擎统一撤——SC_755e2 同一条路；对手的额外回合里附魔还挂着，
    /// 撤的时机是持有者自己的回合结束）。发现走 DecisionSpellTask + CoreCostPools.Spell()（同自然研习
    /// SCH_333 的形状：选中的进手牌），离线池声明 [OfflinePool] 写在本文件（SCH_333 那份在
    /// CoreCostPools.Declarations，这里照 B14H4EmeraldPools 的写法自带，CoreCostPools.cs 不用加行）。
    /// </summary>
    internal static class PlantedEvidence
    {
        internal const int DbfId = 77654;
        internal const int EnchantDbfId = 77655;
        internal const string EnchantId = "REV_313e";

        /// <summary>发现选择的挂起配方键，模块名带版本（全局登记、一次一份）。</summary>
        private const string RecipeKey = "league/rev-313/v1";

        [LeagueCard("REV_313", DbfId, Version = "82bd27743f66")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                new DiscoverThenContinueTask(CoreCostPools.Spell(), recipeDbfId: DbfId),
                new CustomTask((g, c, s, t, stack) => {
                    foreach (var chosen in stack.Playables)
                    {
                        // 选中的那张先进手牌；进得了手（没被满手烧掉）再挂本回合 -2 的减费
                        // （一回合效果，回合结束随它撤——引擎自己的减费收尾同一条路）。
                        Generic.RemoveFromZone(c, chosen);
                        Generic.AddHandPhase(c, chosen);
                        if (chosen.Zone == c.HandZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), s as IPlayable, chosen);
                    }
                    stack.Playables.Clear();
                })) };
        }

        // 离线池声明（发现池「Discovered Spell cards」）：和 CoreCostPools.Declarations 里 SCH_333 那行同一口径，
        // 按属性扫描注册（OfflinePoolAttribute.Collect），主会话不用在 CoreCostPools.cs 里再加行。
        [OfflinePool("REV_313", DbfId)]
        internal static PoolRequirement[] SpellPools() => new[] {
            new PoolRequirement("spell", CoreCostPools.Spell(), new[] { "DRUID" })
        };

        // 收获法术（REV_313e，dbf 77655）：安插证据的减费附魔，卡表文本「Costs (2) less this turn.」，
        // 卡表行自带 TAG_ONE_TURN_EFFECT（338=1），回合结束随一回合效果撤走。
        [LeagueCard(EnchantId, EnchantDbfId, Version = "3e20a19de1ec")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
        }
    }
}
