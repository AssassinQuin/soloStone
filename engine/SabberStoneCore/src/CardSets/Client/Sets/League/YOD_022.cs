using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 冒进的艇长（YOD_022）：「在你使用一张随从牌后，对所有随从造成1点伤害。」
    /// 引擎现成的 AFTER_PLAY_MINION 触发（来源限自己的随从牌）：自己也吃这 1 点伤害。不是法术，不吃法强。
    /// 艇长自己进场的那一次不算：这个触发在出牌序列开始时就校验过名单，它进场后才激活，赶不上自己那一次。
    /// </summary>
    internal static class RiskySkipper
    {
        internal const int DbfId = 56100;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bb0b16d9fa75）。
        [LeagueCard("YOD_022", 56100, Version = "bb0b16d9fa75")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new DamageTask(1, EntityType.ALLMINIONS)
            } };
        }
    }
}
