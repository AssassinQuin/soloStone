using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 放大战刃（REV_509，dbf 78123）：3 费 3/2 武器（恶魔猎手，逐色财宝帮）。
    /// 「在你的英雄攻击后，抽牌，直到你拥有三张牌。」
    /// 触发挂在武器上（AFTER_ATTACK、来源是英雄，写法同灌能战斧 REV_933）；抽的张数是
    /// 「3 − 手牌数」（上凑到 3 张为止，手牌已有三张或更多就不抽；每次英雄攻击都判一次，
    /// 上一刀抽满这一刀就不抽——Genzo the Shark 的引擎原生写法，FuncNumberTask + EnqueueNumberTask）。
    /// 牌库空了抽不出那么多就抽到干为止（引擎 DrawTask 自己的语义，疲劳照算）。
    /// 规则来源：hearthstone.wiki.gg 的 Magnifying Glaive 词条（2026-12-20 读取）：没有
    /// Rulings/Notes 节；24.0.3 起攻击力 3，与卡表行一致。
    /// </summary>
    internal static class MagnifyingGlaive
    {
        [LeagueCard("REV_509", 78123, Version = "266f46ea7f8c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = ComplexTask.Create(
                        new FuncNumberTask(p => {
                            int diff = 3 - p.Controller.HandZone.Count;
                            return diff > 0 ? diff : 0;
                        }),
                        new EnqueueNumberTask(new DrawTask()))
                }
            };
        }
    }
}
