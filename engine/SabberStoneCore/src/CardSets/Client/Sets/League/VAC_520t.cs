using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SeabreezeChalice
    {
        // VAC_520t 与上一张卡共用行为：转发包装，指纹钉 e7f21e7a7c39。
        [LeagueCard("VAC_520t", 106370, Version = "32f0aa0465ed")]
        internal static void Configure_VAC520t(Card card) => Configure(card);
    }
}
