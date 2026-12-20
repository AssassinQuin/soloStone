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
    /// 火热促销（SW_107，dbf 64423）：4 费法术。「可交易 对所有随从造成 $3点伤害。」
    /// 伤害吃法强，分两波打己方和敌方随从。可交易的换牌动作引擎里没有（那是一个玩家动作，
    /// 不是效果），牌上的 TRADEABLE 标签照卡表保留，模拟对局里不生效。
    /// </summary>
    internal static class FireSale
    {
        internal const int DbfId = 64423;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 701be4841924）。
        [LeagueCard("SW_107", 64423, Version = "701be4841924")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new DamageTask(3, EntityType.MINIONS, true),
                new DamageTask(3, EntityType.OP_MINIONS, true)) };
        }
    }
}
