using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Soletos
    {
        private static void Configure(Card card, bool life, bool death)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = life ? new CopyTask(EntityType.SOURCE, Zone.PLAY) : null,
                DeathrattleTask = death ? StateTaskList.Chain(new RandomTask(1, EntityType.ENEMIES),
                    new DamageTask(5, EntityType.STACK)) : null
            };
        }
    }
}
