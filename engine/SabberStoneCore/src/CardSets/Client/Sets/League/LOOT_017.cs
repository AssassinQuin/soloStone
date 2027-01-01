using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 黑暗契约（LOOT_017）：狂野卡表这一版是「消灭一个友方随从。为你的英雄恢复 #8 点生命」。
    /// 自带的旧定义恢复 4 点（LootapaloozaCardsGen 的 CardDefs 行），数值已由基文件刷新写成卡表值；
    /// 行为照卡表文本写在这里，本文件就是这张卡唯一的行为（2026-12-21 双版本退役）。出牌条件在
    /// CardDefs 的登记里（REQ_FRIENDLY_TARGET 等），装在注册表那张上，这里不用再设。
    /// </summary>
    internal static class DarkPact
    {
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（指纹钉 45b2d702f02d）。
        [LeagueCard("LOOT_017", 43128, Version = "45b2d702f02d", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DestroyTask(EntityType.TARGET),
                    new HealTask(8, EntityType.HERO))
            };
        }
    }
}
