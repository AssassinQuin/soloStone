using System.Linq;
using SabberStoneCore.Actions;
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
    /// 失火（WORK_026，dbf 110795）：3 费的法师稀有法术（火焰）。「抽三张牌并将其点燃。3回合后，摧毁其中
    /// 仍在手中的牌。」
    /// 规则出处（Hearthstone Wiki 的 Burndown 页，2026-12-15 下载原页读过；页面 Notes 一节只有一句
    /// 「Burndown works similarly to Immolate. For notes about specific functionality, see that page.」，
    /// 补丁记录只有 30.4.0.206605 的「Added.」，卡面没改过）：
    /// <list type="bullet">
    /// <item>Immolate 页的口径（Burndown 的机制定义页）：「Immolate doesn't discard the affected cards if
    /// they're left unplayed. Instead, it removes them from the game.」「any on-discard effects aren't
    /// activated, and the destroyed cards aren't immediately revealed to the opponent」——烧掉是销毁不是弃牌，
    /// 不触发弃牌效果。烧掉走手牌直进墓地（Keeper of the Flame 的计时销毁同一条路）。</item>
    /// <item>「点燃」：抽进手里的每张挂燃烧记号（WORK_026e，卡表行 dbf 113338「This is Fine」，即 Immolate
    /// 的燃烧记号行）；满手抽进来就烧掉的不设火（坑：抽到的牌不总在手，先查 Zone）。记号
    /// ExpiresOnHandExit：离手即熄灭，所以「仍在手中的牌」就是仍带着记号的牌。</item>
    /// <item>「3回合后」：按方计数，不用回合号当时长——自己的回合结束触发递减（对手的回合终了不递减，
    /// 对手的额外回合也不递减）。点燃那回合的结束算第一次递减，减到 0（点燃后的第三个自己回合的结束）
    /// 销毁仍在手里的。页面没有备注钉这个边界；引擎自己的燃烧机制（HandTimelineRules.ControllerEnd，
    /// CATA_EVENT_001e）就是这个口径，Immolate 页的可视化（第一回合着火、第二回合灰、第三回合烧尽）与
    /// 它一致。与真实对局如有出入，按这一口径记录。</item>
    /// <item>近似：燃烧记号不做复制/变身的转移（引擎自己的燃烧 CopyFire 只认 CATA_EVENT_001e 一张；
    /// 页面对这一路径没有口径）。重印版同记号（同名行）不受影响。</item>
    /// </list>
    /// </summary>
    internal static class Burndown
    {
        internal const int DbfId = 110795;
        internal const int FireDbfId = 113338;

        [LeagueCard("WORK_026", DbfId, Version = "6d41f5973798")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DrawTask(true, 3),
                    new CustomTask(IgniteDrawn))
            };
        }

        // 点燃抽进手里的牌；满手烧掉的不设火。倒计时 NUM_1=3 从 AddEnchantmentBlock 的 num1 带入。
        private static void IgniteDrawn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack?.Playables == null) return;
            foreach (IPlayable drawn in stack.Playables)
            {
                if (drawn.Zone != controller.HandZone) continue;
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_026e"), (IPlayable)source, drawn, 3);
            }
        }

        // 燃烧记号（WORK_026e，dbf 113338）：挂在燃烧的牌上，离手即熄灭（ExpiresOnHandExit），在手的
        // 每个自己回合结束递减，减到 0 销毁（手牌直进墓地，不触发弃牌效果）。计时写法照 KeeperOfFlame
        // （FIR_928e3）：CopyHandTrigger 让挂着的触发活着，触发只在记号主人的回合结束点亮（不带 EitherTurn）。
        [LeagueCard("WORK_026e", FireDbfId, Version = "9442f0fc0997")]
        internal static void ConfigureFire(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.CopyHandTrigger = true;
            card.ExpiresOnHandExit = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(BurnOut) }
            };
        }

        private static void BurnOut(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var actor = (Enchantment)source;
            var held = (IPlayable)actor.Target;
            if (held.Zone != held.Controller.HandZone || --actor[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
            held.Controller.GraveyardZone.Add(held.Controller.HandZone.Remove(held));
        }
    }
}
