using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Chronochiller
    {
        [LeagueCard("TIME_617", 121017, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            DrawReplacementRules.DeclareBoardReplacer(card); // 换抽场随从声明：在场且未被沉默/休眠/待毁时，常规抽牌被替换。
        }
    }
}
