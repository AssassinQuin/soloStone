// 时空跃迁者克罗米（WON_041）的战吼用可续接的四选一处理历史时期。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ChromieTimehopper
    {
        private static readonly string[] Epochs = { "WON_041t", "WON_041t2", "WON_041t3", "WON_041t4" };

        [LeagueCard("WON_041", 102568, Version = "335a0f1eb9aa")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("league/won-041/v1",
                    new DiscoverThenContinueTask(Epochs[0], Epochs[1..]), new CustomTask(Visit))
            };
        }

        private static void Visit(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(stack.Playables.SingleOrDefault() is Spell chosen)) return;
            // 使用本次选择生成的原实体，保留来源并让剩余选项各入库一次。
            var others = controller.SetasideZone.Where(card => card.Id != chosen.Id
                && card[GameTag.CREATOR] == source.Id && Epochs.Contains(card.Card.Id)).ToArray();
            Generic.CastSpell(controller, game, chosen, null, 0);
            foreach (var epoch in others)
            {
                Generic.RemoveFromZone(controller, epoch);
                Generic.ShuffleIntoDeck(controller, source, epoch);
            }
        }

        /// <summary>设置历史时期在主动施放和抽到时共用的法术效果。</summary>
        internal static void ConfigureEpoch(Card card, ISimpleTask effect)
        {
            card.Implemented = true;
            card.Tags[GameTag.CASTSWHENDRAWN] = 1;
            card.Power = new Power { PowerTask = effect, TopdeckTask = new CustomTask(CastDrawnEpoch) };
        }

        private static void CastDrawnEpoch(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // 抽牌流程已经将时期移到旁区并记录抽到时施放，正常施法结算负责移入墓地。
            Generic.CastSpell(controller, game, (Spell)source, null, 0);
            if (game.State == State.RUNNING)
                Generic.Draw(controller);
        }
    }
}
