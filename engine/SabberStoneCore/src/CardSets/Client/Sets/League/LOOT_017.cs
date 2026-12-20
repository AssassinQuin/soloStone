using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 黑暗契约（LOOT_017）：联赛里改为「消灭一个友方随从。为你的英雄恢复 #8 点生命」。
    /// 自带定义恢复 4 点（LootapaloozaCardsGen）。出牌条件已随行为从原卡复制过来，这里不用再设。
    /// </summary>
    internal static class DarkPact
    {
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 45b2d702f02d）。
        [LeagueCard("LOOT_017", 43128, Version = "45b2d702f02d", Corrected = true)]
        internal static void Configure(Card card)
        {
            // 校正版与注册表共用同一份 Power（UseBehaviourFrom），必须换成新对象：改到的才只有联赛对局。
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DestroyTask(EntityType.TARGET),
                    new HealTask(8, EntityType.HERO))
            };
        }
    }
}
