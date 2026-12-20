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
    /// 维希度斯的窟穴（WON_103）：地标（冷却 2，数字来自 facts）。激活时「看手里的 3 张牌，
    /// 选一张弃掉，抽两张牌」：三个选项用 ctx.SampleDistinct 从手里随机抽三个原实体
    /// （此时地标早已离手；不足给现有的张数，手里没牌就不开选择），冷却标签照卡自己的定义，
    /// 激活的花费和耗耐久由 LocationRules 自己做。回答后把选中的真的弃掉
    /// （Generic.DiscardBlock：炉底燃料弃掉抽 2），再抽两张。
    /// </summary>
    internal static class ChamberOfViscidus
    {
        internal const int DbfId = 102646;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 87388b5f1fe6）。
        [LeagueCard("WON_103", 102646, Version = "87388b5f1fe6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            LeagueChoices.AnswerBy(card, Resolve);
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.None,
                Task = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) } };
        }

        // 手里随机抽 3 张（游戏的随机源；SampleDistinct 不另发随机通知）。开成了就到此为止，
        // 抽两张交给回答后的收尾；没开成（手里没牌）就地抽两张。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
        {
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            if (LeagueChoices.PickExisting(ctx, ctx.SampleDistinct(c.HandZone.ToArray(), 3), Resolve)) return;
            new DrawTask(2).Process(g, c, s, t, k);
        });

        // 把选中的那张真的弃掉（它自己的弃牌触发照发），然后抽两张。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            Generic.DiscardBlock(controller, chosen);
            new DrawTask(2).Process(controller.Game, controller, chosen, null, new TaskStack());
        }
    }
}
