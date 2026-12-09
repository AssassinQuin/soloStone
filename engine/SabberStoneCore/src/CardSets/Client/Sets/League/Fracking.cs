using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 液压压裂（WW_092）：「看牌库底 3 张牌，抽一张，销毁其余的。」
    /// 选项就是牌库底的三个原实体（不足给现有的张数，牌库空就没有选择、什么也不发生）。
    /// 回答后先销毁没选中的（Generic.DestroyCardBlock：进墓地并触发它自己“被销毁”的效果，
    /// 炉底燃料抽 2），再把选中的那张抽上来。有选择挂着时回合里什么都做不了，
    /// 所以挂起期间牌库底那三张不会动。
    /// </summary>
    internal static class Fracking
    {
        internal const int DbfId = 102148;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            LeagueChoices.AnswerBy(card, Resolve);
            // 开选择（没开成就没有其余效果）；Deliver 挂在链尾：立刻空跑一遍（target 为 null），
            // 玩家回答后再以选中的实体作为 target 跑一遍。
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 牌库底三张：DeckZone 下标 0 是最底下的那张。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                c.DeckZone.Take(3).ToList(), Resolve));

        // 回答时选择还挂着，选项就是那三张：销毁其余的，把选中的抽上来。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            foreach (int id in controller.Choice.Choices)
            {
                if (id == chosen.Id) continue;
                var other = controller.Game.IdEntityDic[id];
                if (other.Zone == controller.DeckZone) Generic.DestroyCardBlock(controller, other);
            }
            Generic.Draw(controller, chosen);
        }
    }
}
