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
    /// 液力压裂（WW_092）：「看牌库底 3 张牌，抽一张，销毁其余的。」
    /// 选项就是牌库底的三个原实体（不足给现有的张数，牌库空就没有选择、什么也不发生）。
    /// 回答后按选项的顺序逐张处理这三张原实体：轮到选中的那张就把它抽上来（Generic.Draw），
    /// 轮到没选中的就销毁这一张（Generic.DestroyCardBlock：进墓地，当场触发它“被销毁”的效果）。
    /// 真实对局两局的日志都是这个顺序，不是“没选中的先一起销毁、再抽选中的”：
    /// 选项顺序是 [选中的, 另一张, 炉底燃料] 时选中的先进手牌，炉底燃料最后才抽 2；
    /// 是 [炉底燃料, 另一张, 选中的] 时炉底燃料抽的两张先进手牌，选中的最后才进。
    /// 所以手牌里“炉底燃料抽的两张”和“选中的那张”谁在前，取决于选项顺序。
    /// 炉底燃料抽 2 可能把排在它后面的选项抽走（抽到时手牌满就烧掉）：轮到那一张时它已经不在牌库，就不再动它。
    /// 有选择挂着时回合里什么都做不了，所以挂起期间牌库底那三张不会动。
    /// 选项的顺序就是引擎自己的顺序：DeckZone.Take(3)，下标 0（牌库最底下）排在最前。这一点是假设：
    /// 真实对局的日志不记牌库里的位置，看不出选项顺序相对牌库底是哪个方向（最底下的在前，还是这一段最上面的在前），
    /// 两局日志只确定了“结算顺序等于选项顺序”。方向要是反了，手牌里上面那两组的先后也跟着反过来。
    /// </summary>
    internal static class Fracking
    {
        internal const int DbfId = 102148;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 605baacf73a1）。
        [LeagueCard("WW_092", 102148, Version = "605baacf73a1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            LeagueChoices.AnswerBy(card, Resolve);
            // 开选择（没开成就没有其余效果）；Deliver 挂在链尾：立刻空跑一遍（target 为 null），
            // 玩家回答后再以选中的实体作为 target 跑一遍。
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 牌库底三张：DeckZone 下标 0 是最底下的那张。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                c.DeckZone.Take(3).ToList(), Resolve));

        // 回答时选择还挂着，选项就是那三张。先把选项号抄一份，再按这个顺序逐张处理：
        // 选中的那张还在牌库里就抽上来；没选中的还在牌库里就销毁这一张，它“被销毁”的效果当场结算
        // （炉底燃料抽 2，可能把排在后面的选项抽走）；轮到时已经不在牌库的不动。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            var game = controller.Game;
            var offered = controller.Choice.Choices.ToArray();
            foreach (int id in offered)
            {
                var card = game.IdEntityDic[id];
                if (card.Zone != controller.DeckZone) continue;
                if (id == chosen.Id) Generic.Draw(controller, card);
                else Generic.DestroyCardBlock(controller, card);
            }
        }
    }
}
