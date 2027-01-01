using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class FarWatchPost
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 37733b9dc009）。
        [LeagueCard("BAR_074", 62583, Version = "37733b9dc009")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DRAW) {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    if (t is Playable drawn && drawn.Zone == drawn.Controller.HandZone && drawn.Cost < 10)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_074e"), (IPlayable)s, drawn);
                }) } };
        }
    }
}
