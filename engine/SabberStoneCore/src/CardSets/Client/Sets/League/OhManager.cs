using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 把经理叫来！（VAC_460）：「造成 $2 点伤害。连击：获取一张幸运币。」
    /// $2：吃法术强度（DamageTask 的 spellDmg）。目标任意角色。连击任务代替普通任务，所以连击的那一份是「伤害、幸运币」两步。
    /// </summary>
    internal static class OhManager
    {
        internal const int DbfId = 109324;
        private const string Coin = "GAME_005";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d3c98b6e1c10）。
        [LeagueCard("VAC_460", 109324, Version = "d3c98b6e1c10")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power {
                PowerTask = new DamageTask(2, EntityType.TARGET, true),
                ComboTask = StateTaskList.Chain(new DamageTask(2, EntityType.TARGET, true), new AddCardTo(Coin, EntityType.HAND))
            };
        }
    }
}
