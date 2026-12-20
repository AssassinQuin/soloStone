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
    /// 垂钓时光（TSC_916）：「探底。连击：抽一张牌。」
    /// 探底：看牌库底三张（不足给现有的张数），选一张放到牌库顶；牌库空就没有选择。
    /// 两条路都走 LeagueChoices 的现有实体选择（选项就是牌库底的原实体），选择挂起等玩家回答，
    /// 回答的收尾（回调里）把选中的那张放到牌库顶；连击的那份收尾再抽一张（抽到的就是放回顶上的那张）。
    /// 连击任务代替普通任务。牌库空就没有选择，连击的抽牌照发（该吃疲劳就吃疲劳）。
    /// 不能用 DecisionSpellTask 写这份连击：PowerTask 是 DecisionSpellTask 时，出牌的派发只走它带的配方、
    /// 不看 ComboTask（PlayCard 的法术派发），连击那份就永远轮不到。
    /// </summary>
    internal static class GoneFishin
    {
        internal const int DbfId = 72119;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2a46cba65db3）。
        [LeagueCard("TSC_916", 72119, Version = "2a46cba65db3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) =>
                    OpenChoice(game, controller, source, target, stack, combo: false)),
                ComboTask = new CustomTask((game, controller, source, target, stack) =>
                    OpenChoice(game, controller, source, target, stack, combo: true))
            };
        }

        private static void OpenChoice(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack, bool combo)
        {
            bool opened = LeagueChoices.PickExisting(new EffectContext(game, controller.Id, source.Id, target?.Id, stack),
                controller.DeckZone.Take(3).ToList(), chosen => {
                    // 回答时从选中的实体现拿它的主人：快照/重试换了图（CloneExact），闭包里捕获的 controller
                    // 是旧图的对象，配新图的实体会被区域的属主检查挡下（2026-12-16，三局真实记录卡在这上面）。
                    var owner = chosen.Controller;
                    owner.DeckZone.PutOnTop(chosen);
                    if (combo) Generic.Draw(owner);
                });
            if (!opened && combo) Generic.Draw(controller);
        }
    }
}
