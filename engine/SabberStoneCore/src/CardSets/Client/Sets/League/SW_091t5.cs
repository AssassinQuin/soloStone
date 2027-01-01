using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TheDemonSeed
    {

        /// <summary>
        /// 枯萎化身（SW_091t5，改向附魔）：挂在玩家身上的 PreDamage 触发。自己的英雄在自己的回合将受到生命值
        /// 伤害时（护甲吃掉的不算），把这一下改成对敌方英雄的等量伤害。护甲的近似点和邪弦琴一样：
        /// 护甲不足以吃完全部伤害时，护甲本身照扣，改向的是护甲之后的生命值伤害。
        /// </summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3390c4bd06f6）。
        [LeagueCard("SW_091t5", 67548, Version = "3390c4bd06f6")]
        internal static void ConfigureRedirect(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.PREDAMAGE) {
                TriggerSource = TriggerSource.HERO,
                FastExecution = true,
                SingleTask = new CustomTask(Redirect) } };
        }
    }
}
