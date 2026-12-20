using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 强行透支（CORE_SW_114）：「可交易 解锁你过载的法力水晶，并造成等量的伤害。」
    /// 核心版是另一张卡（dbf 102207），SW_114 原版没有上游脚本。按 hearthstone.wiki.gg 的
    /// Overdraft 词条：本回合和下回合的过载结晶都解锁，伤害按两者之和算，吃法强，指定一个目标
    /// （wiki 标 Targeted；模拟里由策略/玩家照引擎的出牌目标规则选）。可交易来自卡表标签（1720）。
    /// </summary>
    internal static class Overdraft
    {
        internal const int DbfId = 102207;
        internal const string Id = "CORE_SW_114";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9ec383f6fcc8）。
        [LeagueCard("CORE_SW_114", 102207, Version = "9ec383f6fcc8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                int amount = c.OverloadLocked + c.OverloadOwed;
                c.OverloadLocked = 0;
                c.OverloadOwed = 0;
                if (amount <= 0 || !(t is ICharacter victim)) return;
                new EffectContext(g, c.Id, s.Id, victim.Id, stack).Damage(victim.Id, amount, spellDamage: true);
            }) };
        }
    }
}
