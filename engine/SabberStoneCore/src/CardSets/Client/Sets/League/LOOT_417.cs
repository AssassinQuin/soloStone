using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 大灾变（LOOT_417）：联赛里改为「消灭所有随从。随机弃两张牌。」（自带是弃掉整手牌，见 LootapaloozaCardsGen）。
    /// 这张卡没有出牌条件。先消灭再弃牌：弃掉的可能是炉底燃料、古尔丹之手，它们触发的抽牌在消灭之后结算。
    /// </summary>
    internal static class Cataclysm
    {
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b0caf196a836）。
        [LeagueCard("LOOT_417", 46286, Version = "b0caf196a836", Corrected = true)]
        internal static void Configure(Card card)
        {
            // 校正版与注册表共用同一份 Power（UseBehaviourFrom），必须换成新对象：改到的才只有联赛对局。
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DestroyTask(EntityType.ALLMINIONS),
                    ComplexTask.DiscardRandomCard(2))
            };
        }
    }
}
