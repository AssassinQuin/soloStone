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
        [LeagueCard("CATA_EVENT_110t7", 123349, StandardModule = true)] internal static void Storm(Card c) => ConfigureEssence(c);
    }
}
