using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 焦油飞溅（TTN_726）：「在本回合中，随从受到的伤害翻倍。造成 $1 点伤害。」
    /// 近似版：结算时给双方战场上每个随从挂上附魔 TTN_726e（受到的伤害翻倍，回合结束撤掉），然后才打那 1 点（吃法术强度）。
    /// 差别：这张法术结算之后才召唤出来的随从，这个回合受到的伤害不翻倍（照文本应该也算）。
    /// 做全要引擎的受伤结算里有一个“本回合随从受伤翻倍”的开关，现在只有挂在单个角色身上的受伤前触发器，补卡范围里做不了。
    /// </summary>
    internal static class TarSlick
    {
        internal const int DbfId = 97736;
        internal const int OilyDbfId = 97734;     // TTN_726e
        private const string OilyId = "TTN_726e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 396dc474b299）。
        [LeagueCard("TTN_726", 97736, Version = "396dc474b299")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new AddEnchantmentTask(OilyId, EntityType.ALLMINIONS),
                new DamageTask(1, EntityType.TARGET, true)) };
        }

        // TTN_726e：「随从受到的伤害翻倍，直到回合结束。」挂在随从身上，受伤前把这一次的伤害翻倍
        // （写法同 QuantumDestabilizer 的受伤前触发器）。卡表里这张附魔没有“一回合”标签，文本说回合结束为止，这里补上。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d55ba8cb3ba5）。
        [LeagueCard("TTN_726e", 97734, Version = "d55ba8cb3ba5")]
        internal static void ConfigureOily(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power { Trigger = new Trigger(TriggerType.PREDAMAGE) {
                TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                FastExecution = true,
                SingleTask = new CustomTask((game, controller, source, target, stack) =>
                    game.CurrentEventData.EventNumber = DamageArithmetic.Double(game.CurrentEventData.EventNumber, 1))
            } };
        }
    }
}
