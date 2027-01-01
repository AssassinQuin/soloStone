using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Rajh
    {
        [LeagueCard("BE_004",132353, StandardModule = true)]
        internal static void Configure(Card card) => AssembleRules.Configure(card);
    }
}
