using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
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
    /// 处理证据（REV_507，dbf 78117）：0 费法术。「在本回合中，使你的英雄获得+3攻击力。
    /// 从你的3张手牌中选择一张洗入你的牌库。」
    /// 先给英雄挂衍生附魔 REV_507e（+3 攻击，回合结束触发自移除，即“本回合”）；
    /// 再从手里随机看 3 张（不足给现有的张数，手里没牌就不开选择），玩家选一张洗回牌库
    /// （LeagueChoices 的挂起选择，写法同液压压裂）。
    /// </summary>
    internal static class DisposeOfEvidence
    {
        internal const int DbfId = 78117;
        internal const int EnchantDbfId = 78187;
        internal const string EnchantId = "REV_507e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4a7b0fa3a181）。
        [LeagueCard("REV_507", 78117, Version = "4a7b0fa3a181")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            LeagueChoices.AnswerBy(card, Resolve);
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new AddEnchantmentTask(EnchantId, EntityType.HERO), OpenChoice, LeagueChoices.Deliver) };
        }

        // 衍生附魔：英雄 +3 攻击，只到本回合结束。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4d3fe7f1ca70）。
        [LeagueCard("REV_507e", 78187, Version = "4d3fe7f1ca70")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.Attack_N(3)),
                Trigger = new Trigger(TriggerType.TURN_END) {
                    RemoveAfterTriggered = true, SingleTask = RemoveEnchantmentTask.Task }
            };
        }

        // 手里随机看 3 张开选择；手里没牌就不开（后面的洗牌也就没有）。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) => {
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            LeagueChoices.PickExisting(ctx, ctx.SampleDistinct(c.HandZone.ToArray(), 3), Resolve);
        });

        // 选中的那张原实体洗回牌库（先离手，再洗入——ShuffleIntoDeck 自己不挪出原区域）。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            Generic.RemoveFromZone(controller, chosen);
            Generic.ShuffleIntoDeck(controller, chosen, chosen);
        }
    }
}
