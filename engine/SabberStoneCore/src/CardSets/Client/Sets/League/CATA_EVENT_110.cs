using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    public static partial class DragonSoulShattered
    {
        [LeagueCard("CATA_EVENT_110", 123345, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Start of Game 碎成 Essence 的特殊卡不生成）。
            StartOfGameRules.Declare(card, Break);
        }
    }
}
