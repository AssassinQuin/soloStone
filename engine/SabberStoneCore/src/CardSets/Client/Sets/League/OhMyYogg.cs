using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 古神在上！（DMF_236）：「奥秘：在你的对手施放一个法术时，使其改为随机施放一个法力值消耗相同的法术。」
    /// 对手从手里打出法术时（CAST_SPELL 触发，法术结算之前；奥秘只在对手的回合生效，引擎的规则）：
    /// 原来那一张不算施放，走「法术反制」同一条路（CANT_PLAY，并把这一轮已验证的触发作废），奥秘翻开进墓地；
    /// 然后对手改为施放一个费用相同的随机法术：用引擎的随机施放任务（CastRandomSpellTask），候选是本局随机池里
    /// 费用相同的法术，随机目标，它开出来的选择由引擎随手答掉。费用看那一张实际付的。
    /// 和别的奥秘一样，由效果施放的法术（不是从手里打出的）不触发它。
    /// </summary>
    internal static class OhMyYogg
    {
        internal const int DbfId = 61187;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6f4ad33a3153）。
        [LeagueCard("DMF_236", 61187, Version = "6f4ad33a3153")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    FastExecution = true,
                    SingleTask = ComplexTask.Secret(
                        new SetGameTagTask(GameTag.CANT_PLAY, 1, EntityType.TARGET),
                        new FuncNumberTask((IPlayable p) => {
                            Trigger.InvalidateAll(p.Game);
                            return 0;
                        }),
                        new CustomTask(CastRandomSpellOfSameCost))
                }
            };
        }

        // t 是被替掉的那张法术，它的控制者就是施法者：随机施放任务的来源传它，任务内部用来源的控制者施放。
        private static void CastRandomSpellOfSameCost(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Spell replaced)) return;
            int cost = replaced[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];
            new CastRandomSpellTask(card => card.Cost == cost).Process(game, controller.Opponent, replaced, null, null);
        }
    }
}
