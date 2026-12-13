using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 大主教奈丽（GDB_846，dbf 111074）：3 费 3/4 的猎人传说德莱尼。卡表文本「战吼：将你的英雄技能替换为追踪（发现一张你牌库中的牌）。」
    /// 规则出处（Hearthstone Wiki 的 Exarch Naielle 页，2026-12-13 下载原页读过）：卡面「Battlecry: Replace your Hero Power with Tracking
    /// (Discover a card from your deck).」；版本是补丁记录的最后一条「Patch 31.0.0.210009 (2024-10-29): Added.」。页面没有备注一节。
    /// 换技能走引擎的 ReplaceHeroPower。追踪（GDB_846hp）是衍生英雄技能，1 费：从自己的牌库里发现一张牌（LeagueDiscover.FromDeck，
    /// 选项是牌库里的牌，每个卡牌身份最多一个），回答后把选中的原实体抽上来。技能开出的是一个会等的选择，写法同从牌库发现的那几张法术
    /// （StateTaskList.Suspendable）。
    /// </summary>
    internal static class ExarchNaielle
    {
        internal const string Tracking = "GDB_846hp";

        [LeagueCard("GDB_846", 111074, Version = "8a91fe1634c2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    new ReplaceHeroPower(Cards.FromId(Tracking)).Process(g, c, s, t, k);
                })
            };
        }

        // 追踪（GDB_846hp，dbf 114016）：「发现一张你牌库中的牌。」1 费英雄技能，只作为奈丽换上的技能出现。
        [LeagueCard("GDB_846hp", 114016, Version = "c66d07dffa72")]
        internal static void ConfigureTracking(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = StateTaskList.Suspendable("league/gdb-846-tracking/v1",
                    LeagueDiscover.FromDeck(_ => true),
                    new CustomTask((g, c, s, t, k) => {
                        LeagueDiscover.DrawChosen(g, c, k);
                    }))
            };
        }
    }
}
