using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 碎冰蹒跚者（TID_078）：「战吼：你的下一个亡语随从的法力值消耗减少（1）点，但会在使用后立即死亡。」
    /// 战吼给施法者挂上附魔 TID_078e，减费和“使用后立即死亡”都在附魔上；打出下一个亡语随从之前一直在（文本没有“本回合”）。
    /// </summary>
    internal static partial class Shattershambler
    {
        internal const int DbfId = 76259;
     // TID_078e
        private const string ShamblesId = "TID_078e";

        // 亡语随从：卡表上带亡语的随从，或者后来被加了亡语的。
        private static readonly SelfCondition IsDeathrattleMinion = new SelfCondition(p => p is Minion minion && minion.HasDeathrattle);

        private static void KillThenExpire(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // 打出的随从结算完已经不在战场上的（比如被自己的战吼送回了手牌）没有可摧毁的东西，附魔照样用掉。
            if (target is Minion minion && minion.Zone == minion.Controller.BoardZone) minion.Destroy();
            RemoveEnchantmentTask.Task.Process(game, controller, source, null, stack);
        }
    }
}
