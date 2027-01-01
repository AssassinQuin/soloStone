// 铁锈特使拉斯维克斯的亡语和九种终极传说随从的效果。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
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
    internal static partial class EnvoyRustwix
    {

        // 终极坎雷萨德（BT_309t）按死亡事件抽样。同名恶魔死亡两次应有两份候选，较早死亡的也能被选中。
        [LeagueCard("BT_309t", 57155, Version = "84ba20b72885")]
        internal static void ConfigureKanrethadPrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    int count = System.Math.Min(3, controller.BoardZone.FreeSpace);
                    if (count <= 0) return;
                    var deaths = game.HistoryFacts.Query.FriendlyDeaths(controller.Id, race: Race.DEMON).ToArray();
                    if (deaths.Length > count)
                    {
                        deaths = deaths.ChooseNElements(count, game.Random);
                        game.OnRandomHappened(true);
                    }
                    foreach (var death in deaths)
                    {
                        if (controller.BoardZone.IsFull) return;
                        ComplexTask.SummonRecordedDeath(controller, source, death);
                    }
                })
            };
        }
    }
}
