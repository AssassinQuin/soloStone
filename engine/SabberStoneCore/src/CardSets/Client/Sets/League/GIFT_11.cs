using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 古尔丹的礼物（GIFT_11，dbf 103664）：「发现一张临时的死亡缠绕，灵魂虹吸或扭曲虚空。」
    /// 三张是固定的三张牌，一起作为选项（挂起选择，对局外用 Game.GetPendingDecisions / TryAnswer 回答；
    /// 被别的效果间接施放时引擎自己随机选完）。选中的进手牌并标成临时（TemporaryRules.Make：回合结束时
    /// 弃掉）；手牌满了选中的牌进不了手，也就不标。写法照加尔鲁什的礼物（GIFT_07）、玛法里奥的礼物
    /// （GIFT_10）：选完的收尾和开场用同一个任务，这样收尾用的委托在卡牌的 Power 图里，快照能找回。
    /// 文本只写了卡名；这里取狂野里能带的三个印刷版：死亡缠绕 EX1_302、灵魂虹吸 EX1_309、扭曲虚空 EX1_312
    /// （基文件刷新把卡表值写进了行里，费用和卡表一致）。
    /// </summary>
    internal static class GuldaNsGift
    {
        internal const int DbfId = 103664;

        /// <summary>死亡缠绕、灵魂虹吸、扭曲虚空。</summary>
        private static readonly string[] Offers = { "EX1_302", "EX1_309", "EX1_312" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 491ef8a0a4da）。
        [LeagueCard("GIFT_11", 103664, Version = "491ef8a0a4da")]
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
