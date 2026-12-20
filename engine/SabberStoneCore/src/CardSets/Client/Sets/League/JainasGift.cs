using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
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
    /// 吉安娜的礼物（GIFT_02，dbf 103655）：1 费法术。「发现一张临时的寒冰箭，奥术智慧或火球术。」
    /// 三个固定选项（寒冰箭 CS2_024、奥术智慧 CS2_023、火球术 CS2_029），回答后选中的那张进手牌，
    /// 再经 TemporaryRules.Make 标成临时牌（回合结束时弃掉，和 The Soularium 一个机制）。
    /// </summary>
    internal static class JainasGift
    {
        internal const int DbfId = 103655;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8f81d2bb7189）。
        [LeagueCard("GIFT_02", 103655, Version = "8f81d2bb7189")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Suspendable("league/gift-02-jainas-gift/v1",
                // 卡面说「发现」（固定的三张也是发现）：选择按发现记，答完发「在你发现一张牌后」
                // （league-discover-event 的扫描核对；Discover 页 Notes：玩家必须从给的牌里选一张）。
                new DiscoverThenContinueTask(DiscoverRealRules.PrepareDiscover, "CS2_024", "CS2_023", "CS2_029"),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null) return;
                    Generic.RemoveFromZone(c, chosen);
                    // 先标临时再进手牌（次序同玛法里奥的礼物）：选择挂起期间手牌可能满了，选中的牌进不了手牌就被烧掉，
                    // 事后就不能再给它标临时（2026-12-11 冒烟局种子 29：灰贤鹦鹉重复投影球，投影球重复这张牌时抛过
                    // “Temporary requires a hand card or an ungranted card”）。
                    TemporaryRules.Make(chosen);
                    Generic.AddHandPhase(c, chosen);
                })) };
        }
    }
}
