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
    /// 米斯塔·维斯塔（VAC_519）：法师游客。「战吼：3回合后，再次使用你在这三回合期间施放过的所有法术。」
    /// 游客是组牌的规则（牌表里可以带法师牌），对局里没有效果；这个引擎的狂野对局不检查职业（tracker 第 6 节）。
    /// 「3回合后」照引擎里延后几回合的做法（BE 的 Setesh、EMERALD_DREAM 的 Aviana）：战吼时给控制者挂一个计时附魔
    /// VAC_519t3（美丽远景，就是这段延后效果的那张衍生法术，这里当计时的载体），回合开始触发倒数，数到 0 结算。
    /// 计时附魔挂在控制者身上，所以米斯塔·维斯塔死了、被沉默了也照样结算。
    /// 「在这期间施放过的法术」按控制者的出牌记录（Controller.PlayHistory）算：战吼时记下“到现在为止打过几张”，
    /// 到时候从那之后打出的法术逐张再放一次。记录里只有打的是哪张牌，没有原目标，所以每张都走引擎的
    /// AutoPlayRules.Play：有目标的法术随机选一个合法目标，抉择的法术随机选一边，要回答的选择也由它随机答完。
    /// </summary>
    internal static class MistahVistah
    {
        internal const int DbfId = 105893;
        internal const int VistaDbfId = 107900;

        // 「3回合后」：自己回合开始时倒数。
        private const int Turns = 3;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9bd183fff7f3）。
        [LeagueCard("VAC_519", 105893, Version = "9bd183fff7f3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                    // 脚本位 1 是倒数，脚本位 2 是出牌记录的起点（战吼结算时这张随从已经记在记录里）。
                    Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_519t3"), (IPlayable)s, c, Turns, c.PlayHistory.Count))
            };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6a4d692f0691）。
        [LeagueCard("VAC_519t3", 107900, Version = "6a4d692f0691")]
        internal static void ConfigureVista(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                SingleTask = new CustomTask(Replay)
            } };
        }

        private static void Replay(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var timer = (Enchantment)source;
            if (--timer[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
            int from = timer[GameTag.TAG_SCRIPT_DATA_NUM_2];
            timer.Remove();
            // 再放的法术不进出牌记录；先抄一份，结算中记录变了也不影响。
            foreach (var entry in controller.PlayHistory.Skip(from).ToArray())
            {
                if (game.State == State.COMPLETE) return;
                if (entry.SourceCard.Type != CardType.SPELL) continue;
                AutoPlayRules.Play(Entity.FromCard(controller, entry.SourceCard,
                    new EntityData { [GameTag.CREATOR] = timer.Id, [GameTag.DISPLAYED_CREATOR] = timer.Id }), timer);
            }
        }
    }
}
