using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 天灾补给（RLK_533，dbf 84261）：「抽三张牌，从中选择一张弃掉。」先抽三张（手牌满会烧掉，
    /// 烧掉的算抽到），然后从刚抽进来的那些里挂起选择挑一张弃掉（对局外用 Game.GetPendingDecisions /
    /// TryAnswer 回答；被别的效果间接施放时引擎自己随机选完）；一张都没抽到就没有选择，什么也不发生。
    /// </summary>
    internal static class ScourgeSupplies
    {
        internal const int DbfId = 84261;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 06de43bfdd7b）。
        [LeagueCard("RLK_533", 84261, Version = "06de43bfdd7b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Chain(DrawThree, LeagueChoices.Deliver) };
        }

        private static readonly ISimpleTask DrawThree = new CustomTask((g, c, s, t, k) =>
        {
            int before = c.HandZone.Count;
            for (int i = 0; i < 3; i++) Generic.Draw(c);
            // 刚抽进来的实体在手里排最后；被烧掉的不在，就少选一张。
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                c.HandZone.Skip(before).ToArray(), Discard);
        });

        private static void Discard(IPlayable chosen)
        {
            var controller = chosen.Controller;
            if (chosen.Zone == controller.HandZone) Generic.DiscardBlock(controller, chosen);
        }
    }
}
