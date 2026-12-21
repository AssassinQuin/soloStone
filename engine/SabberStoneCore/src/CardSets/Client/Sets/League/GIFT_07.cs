using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 加尔鲁什的礼物（GIFT_07）：「发现一张临时的斩杀，盾牌格挡或绝命乱斗。」
    /// 三张是固定的三张牌，一起作为选项（EffectContext.Discover，引擎自己的 GENERAL 选择，对局外面用
    /// ChooseTask 答），选中的进手牌。选中的那张标成临时（TemporaryRules.Make）：回合结束时弃掉。
    /// 手里满了选中的牌进不了手，也就不标。
    /// 文本只写了卡名，没写哪一版；这里用狂野里能带的三个印刷版：斩杀 CS2_108、盾牌格挡 EX1_606、
    /// 绝命乱斗 EX1_407（基文件刷新把卡表值写进了行里，费用和卡表一致）。卡牌维基的“相关卡牌”栏链的是核心版的
    /// 斩杀和盾牌格挡，和这里不同，是没查实的地方。
    /// 选完的收尾和开场用同一个任务（Resolve）：第一次调用没有目标，选完那次的目标是选中的牌
    /// （同 EMERALD_DREAM 的 RiteOfAtrocity）。这样收尾用的委托在卡牌的 Power 图里，
    /// 对局快照按定义找回它（ContinuationRegistry 只认 Power 图里登记过的委托）。
    /// </summary>
    internal static class GarroshsGift
    {
        internal const int DbfId = 103660;

        /// <summary>斩杀、盾牌格挡、绝命乱斗。</summary>
        private static readonly string[] Offers = { "CS2_108", "EX1_606", "EX1_407" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4beb522af72d）。
        [LeagueCard("GIFT_07", 103660, Version = "4beb522af72d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Resolve) };
        }

        private static void Resolve(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // 选完那一次带着选中的牌：它此时已经进了手牌，标成临时。手里满了它没进手，不标。
            if (target != null)
            {
                if (target.Zone == controller.HandZone) TemporaryRules.Make(target);
                return;
            }
            var offers = Offers.Select(id => MatchDefinitions.Resolve(game, Cards.FromId(id))).ToArray();
            new EffectContext(game, controller.Id, source.Id).Discover(offers, ChoiceAction.HAND, new CustomTask(Resolve));
        }
    }
}
