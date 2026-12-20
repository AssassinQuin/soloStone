using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 剑刃风暴（BT_117）：「对所有随从造成 $1 点伤害。重复此效果，直到某个随从死亡。」
    /// 每次重复是对双方全部随从各来 1 点伤害（吃法强），走 DamageTask(ALLMINIONS)，和别的“对所有随从造成伤害”同一个任务。
    /// 每次重复之后看场上有没有随从生命降到 0 以下（或者本来就在等死）：有就停，没有再来一次。
    /// 死亡不在这里逐次结算，统一等到法术结算完；所以没死人的那几次重复之间不插死亡阶段，
    /// 死了人的那一次之后亡语照常在法术之后结算。
    /// 这一次重复谁都没有变化（生命和圣盾都原样，都被免疫这类挡住）时也停，免得无限循环；
    /// 只掉了圣盾不算“没变化”，下一次重复才轮到掉生命。
    /// </summary>
    internal static class Bladestorm
    {
        internal const int DbfId = 56504;

        /// <summary>这一回合法术里最多重复多少次；随从生命有限，正常情况远用不到。</summary>
        private const int Limit = 10000;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e51cff0ab677）。
        [LeagueCard("BT_117", 56504, Version = "e51cff0ab677")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(RepeatUntilOneDies) };
        }

        private static void RepeatUntilOneDies(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            for (int round = 0; round < Limit; round++)
            {
                var before = Board(controller).Select(State).ToArray();
                new DamageTask(1, EntityType.ALLMINIONS, true).Process(game, controller, source, target, stack);
                // 有随从死了就停。
                if (Board(controller).Any(m => m.Zone.Type != Zone.PLAY || m.Health <= 0 || m.ToBeDestroyed)) return;
                // 谁都没有变化：再来也不会死人，停。
                if (before.SequenceEqual(Board(controller).Select(State))) return;
            }
        }

        private static IEnumerable<Minion> Board(Controller controller) =>
            controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable);

        private static (int Id, int Health, bool Shield) State(Minion minion) => (minion.Id, minion.Health, minion.HasDivineShield);
    }
}
