using System;
using System.Collections.Generic;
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
    /// 奇迹推销员（WW_331）：「亡语：获取一张可交易的蛇油。」可交易来自定义里的 TRADEABLE 标签，
    /// 亡语就是把蛇油（WW_331t）发进手牌。
    /// </summary>
    internal static class MiracleSalesman
    {
        internal const int DbfId = 100101;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 525660caabd6）。
        [LeagueCard("WW_331", 100101, Version = "525660caabd6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new AddCardTo("WW_331t", EntityType.HAND) };
        }

        private static void Token(Card card)
        {
            card.Implemented = true;
        }

        // 蛇油（WW_331t）：0 费可交易法术，「造成 $0 点伤害」——基础 0 点，法术伤害加成照常往上加
        // （SpellDamageRules.Amount 读的是施法者的法术伤害）。需要目标。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cb1c0348de51）。
        [LeagueCard("WW_331t", 100102, Version = "cb1c0348de51")]
        internal static void ConfigureSnakeOil(Card card)
        {
            Token(card);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                new DamageTask(SpellDamageRules.Amount((IPlayable)s, 0), EntityType.TARGET).Process(g, c, s, t, k)) };
        }
    }
}
