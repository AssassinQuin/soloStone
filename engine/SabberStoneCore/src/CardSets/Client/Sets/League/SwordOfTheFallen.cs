using System.Linq;
using SabberStoneCore.EffectSystem;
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
    /// 逝者之剑（BAR_875）：「在你的英雄攻击后，从你的牌库中施放一个奥秘。」
    /// 触发挂在武器上（AFTER_ATTACK，来源是装备者的英雄），装备时激活、武器离场时移除；英雄每次攻击结算完触发一次。
    /// 从牌库的奥秘里随机挑一张「施放」（EffectContext.CastSpell，算 Effect 施放，记进历史事实）：已经在场的同名奥秘
    /// 不挑（再施放一次只会失败）；奥秘区满了、牌库里没有可施放的奥秘就什么都不做。施放出来的奥秘和手里打的一样，
    /// 要等到本回合结束才生效。
    /// </summary>
    internal static class SwordOfTheFallen
    {
        internal const int DbfId = 62926;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8f39b7dd8716）。
        [LeagueCard("BAR_875", 62926, Version = "8f39b7dd8716")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask(CastSecretFromDeck)
                }
            };
        }

        private static void CastSecretFromDeck(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.SecretZone.IsFull) return;
            var secrets = controller.DeckZone
                .Where(p => p.Card.IsSecret && !controller.SecretZone.HasSameCard(p.Card)).ToArray();
            if (secrets.Length == 0) return;
            var secret = secrets[game.Random.Next(secrets.Length)];
            if (secrets.Length > 1) game.OnRandomHappened(true);
            new EffectContext(game, controller.Id, source.Id).CastSpell(secret.Id, HistoryCastKind.Effect);
        }
    }
}
