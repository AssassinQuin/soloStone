using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 换挡漂移（TTN_922）：「将你最左边的两张手牌洗入你的牌库。抽三张牌。」
    /// 结算时这张法术已经离手，所以手里最左边的两张就是玩家看到的最左边两张（不足两张就洗现有的）。洗牌走引擎的
    /// MoveToDeck（Remove、Reset、Generic.ShuffleIntoDeck 正路），然后抽三张。
    /// </summary>
    internal static class GearShift
    {
        internal const int DbfId = 97215;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 073a7023fb14）。
        [LeagueCard("TTN_922", 97215, Version = "073a7023fb14")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var leftmost = new List<IPlayable>();
                for (int i = 0; i < 2 && i < controller.HandZone.Count; i++) leftmost.Add(controller.HandZone[i]);
                if (leftmost.Count > 0)
                    new MoveToDeck(EntityType.STACK).Process(game, controller, source, null, new TaskStack { Playables = leftmost });
                new DrawTask(3).Process(game, controller, source, target, stack);
            }) };
        }
    }
}
