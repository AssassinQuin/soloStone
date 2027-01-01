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
        // VAC_520t2 与上一张卡共用行为：转发包装，指纹钉 992d5fbef7b1。
        [LeagueCard("VAC_520t2", 106371, Version = "992d5fbef7b1")]
        internal static void Configure_VAC520t2(Card card) => Configure(card);
    }
}
