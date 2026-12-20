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
    /// 陷坑蜘蛛（WW_300，dbf 98734）：2 费 2/3 野兽，潜行、剧毒。
    /// 「在你的对手使用一张随从牌后，攻击该随从。」敌方打出随从的触发（TriggerSource.ENEMY），
    /// 照 BriarspawnDrake 的写法用 AttackTask 强制攻击（跳过前置校验，召唤斋期也照打）。
    /// 打出的随从已经不在场上、休眠或免疫时不动；攻击会自然解除潜行，战斗结算带上剧毒。
    /// </summary>
    internal static class TrapdoorSpider
    {
        internal const int DbfId = 98734;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e3181de3ab70）。
        [LeagueCard("WW_300", 98734, Version = "e3181de3ab70")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (!(t is Minion played) || played.Zone != played.Controller.BoardZone
                            || played.Untouchable || played.IsImmune) return;
                        if (!(s is Minion spider) || spider.Zone != c.BoardZone || spider.Untouchable) return;
                        new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, s, t, k);
                    })
                }
            };
        }
    }
}
