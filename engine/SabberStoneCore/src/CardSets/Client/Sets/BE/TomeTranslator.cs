using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TomeTranslator
    {
        private const GameTag Selected = TurnQueueRules.TomeSelection;
        private static readonly string[] Forms = { "BE_327t", "BE_327t1", "BE_327t2", "BE_327t3" };
        internal static OfflinePoolFilter Pool => OfflinePoolFilter.Random(type:CardType.MINION,minCost:2,maxCost:2,keyword:GameTag.DEATHRATTLE);
        [OfflinePool("BE_327",129235)]
        internal static PoolRequirement[] Pools() => new[]{new PoolRequirement("two-cost-deathrattle",Pool,new[]{"NEUTRAL"}, destination: PoolDestination.Summon)};
        [OfflinePool("BE_327t",129236)]
        internal static PoolRequirement[] FormPools() => Pools();
        private static IPlayable Reveal(IPlayable source)
        {
            int selected=source[Selected];
            if(selected==0) selected=Cards.FromId(Forms[source.Game.Random.Next(Forms.Length)]).AssetId;
            source[Selected]=0;source[GameTag.TAG_SCRIPT_DATA_NUM_1]=0;
            return Generic.ChangeEntityBlock(source.Controller,source,Cards.FromAssetId(selected),false);
        }
    }
}
