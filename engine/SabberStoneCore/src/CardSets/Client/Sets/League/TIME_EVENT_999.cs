using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SandsOfTime
    {
        [LeagueCard("TIME_EVENT_999", 121675, StandardModule = true)]
        internal static void Configure(Card card)
        {
            // 倒带一次定型申报（Model.Rewind.RewindRules 读）：时光之沙倒带后定型为 t 形态，定型态不可再倒带。
            Model.Rewind.RewindRules.DeclareConsume("TIME_EVENT_999", "TIME_EVENT_999t");
            ConfigureSpell(card);
        }
    }
}
