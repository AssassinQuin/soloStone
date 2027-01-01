using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SharpEyedLookout
    {
        private static int Preview(IPlayable source) => source.Controller.DeckZone.LastOrDefault()?.Card.AssetId ?? 0;
        private static int PreviewText(IPlayable source) => Preview(source) == 0 ? 0 : 1;
    }
}
