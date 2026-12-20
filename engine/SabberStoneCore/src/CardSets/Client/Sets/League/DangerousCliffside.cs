using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 惊险悬崖（VAC_929，dbf 106614）：地标（耐久 3 随卡表）。「召唤两个1/1并具有冲锋的海盗。
    /// 在你的英雄攻击后，重新开启本地标。」
    /// 激活时召唤两个近似海盗代币（飞行员帕奇斯同一张：卡表里没有冲锋海盗代币，用 1/1 突袭海盗
    /// CAP_105t 顶替）；激活的花费和冷却由 LocationRules 自己结算。触发挂在地标上，
    /// 己方英雄每次攻击后把它重新开启（LocationRules.Reopen：解除疲劳、清掉冷却），本回合可再激活。
    /// </summary>
    internal static class DangerousCliffside
    {
        internal const int DbfId = 106614;
        // 近似：代币缺席，用 1/1 突袭海盗顶替 1/1 冲锋海盗（同 PatchesThePilot）。
        internal const string PirateId = PatchesThePilot.PirateId;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a7fa0ef06544）。
        [LeagueCard("VAC_929", 106614, Version = "a7fa0ef06544")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation {
                    Target = LocationTargetKind.None,
                    Task = new SummonTask(PirateId, 2)
                },
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (s is BoardObject location && location.Zone == c.BoardZone)
                            LocationRules.Reopen(location);
                    })
                }
            };
        }
    }
}
