using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BobTheBartender
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 83ce17286751）。
        [LeagueCard("BG31_BOB", 117723, Version = "f60e96a31fda")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/bg31-bob/v1",
                new DiscoverThenContinueTask("BG31_BOBt", "BG31_BOBt2", "BG31_BOBt3", "BG31_BOBt4"),
                new CustomTask(Act)) };
        }
    }
}
