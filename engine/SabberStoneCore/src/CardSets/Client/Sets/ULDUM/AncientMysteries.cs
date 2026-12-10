using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.ULDUM
{
    /// <summary>
    /// 远古之谜（ULD_726，法师 2 费法术）：「从你的牌库抽一张奥秘。该牌法力值消耗为（0）。」
    /// 抽特定实体照 Fracking 的 Generic.Draw(controller, 实体)；置 0 费照 Far Sight 的
    /// AddAuraEffect 挂 STACK 链，效果用 Effects.SetCost(0)。牌库里没奥秘：不抽，空过。
    /// 奥秘的判定照 DiscoverTask：实体上 GameTag.SECRET == 1（卡类型仍是 SPELL）。
    /// </summary>
    internal static class AncientMysteries
    {
        internal const int DbfId = 54772;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = StateTaskList.Chain(
                    new CustomTask(DrawASecret),
                    new AddAuraEffect(Effects.SetCost(0), EntityType.STACK))
            };
        }

        // 把牌库里第一张奥秘抽到手上并放进 stack，给下一步挂 0 费；没有就给空 stack
        //（惯例：任务永远给 stack.Playables 赋数组，下游 AddAuraEffect 对空数组安全、对 null 崩）。
        private static void DrawASecret(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var secret = controller.DeckZone.FirstOrDefault(p => p[GameTag.SECRET] == 1);
            if (secret == null)
            {
                stack.Playables = Array.Empty<IPlayable>();
                return;
            }
            Generic.Draw(controller, secret);
            stack.Playables = new[] {secret};
        }
    }
}
