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
    internal static partial class MiracleSalesman
    {

        // 蛇油（WW_331t）：0 费可交易法术，「造成 $0 点伤害」——基础 0 点，法术伤害加成照常往上加
        // （SpellDamageRules.Amount 读的是施法者的法术伤害）。需要目标。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cb1c0348de51）。
        [LeagueCard("WW_331t", 100102, Version = "e7a67e39a055")]
        internal static void ConfigureSnakeOil(Card card)
        {
            Token(card);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                new DamageTask(SpellDamageRules.Amount((IPlayable)s, 0), EntityType.TARGET).Process(g, c, s, t, k)) };
        }
    }
}
