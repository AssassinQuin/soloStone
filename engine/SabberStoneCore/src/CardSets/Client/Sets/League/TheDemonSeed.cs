using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 恶魔之种任务线（SW_091，dbf 64900）：「任务线：在你的回合中受到12点伤害。奖励：吸血。
    /// 对敌方英雄造成 $3 点伤害。」三段任务，每段都数「你的英雄在你的回合受到的伤害」，凑满 12 点
    /// 这一段就完成：
    ///   SW_091 恶魔之种   → 奖励立即结算（吸血，对敌方英雄 3 点；任务牌自带 LIFESTEAL 标签，
    ///                        DamageTask 以它为来源自动回血），下一段「建立连接」（SW_091t）直接进入任务位；
    ///   SW_091t 建立链接   → 同样的奖励，下一段「完成仪式」（SW_091t3）直接进入任务位；
    ///   SW_091t3 完成仪式  → 奖励「枯萎化身塔姆辛」（SW_091t4）进手牌（手满等空位，照卡牌奖励的走法）。
    /// 换段走线上读法（Questline 页 lead，2026-12-13 起引擎照它：完成的当场把下一段装进任务位），
    /// 不用费用、不经手牌；完成的那一下伤害不带给下一段（超额伤害不结转，见页 Notes）。
    /// 进度记账用引擎的任务系统：QuestDefinition 注册每段的进度和奖励（前两段 NextStepIntoPlay 装下一段，
    /// 末段 CardToHand 把枯萎化身塔姆辛送进手牌），即时奖励部分经 QuestRules.RegisterDamageListener
    /// 在伤害记账里补发。
    /// 引擎只把本方来源的伤害送进监听（QuestRules.HasDamageListener(source.Controller)）——
    /// 任务线打伤害流靠自伤，这与它的主用途一致；疲劳和对方来源的间接伤害不记进度，是引擎的口径。
    /// 卡表没给这三段 QUEST 机制标签，生成器按文本补上了（tools/gen_league_facts.py 的 QUESTLINE_QUESTS）。
    /// </summary>
    internal static class TheDemonSeed
    {
        internal const int DbfId = 64900;
        internal const int StepTwoDbfId = 64901;
        internal const int StepThreeDbfId = 65160;
        internal const int TamsinDbfId = 67547;
        internal const int RedirectDbfId = 67548;

        private const int RequiredDamage = 12;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e0ac85e61e01）。
        [LeagueCard("SW_091", 64900, Version = "e0ac85e61e01")]
        internal static void Configure(Card card) =>
            QuestStep(card, StepTwoDbfId, "SW_091t", QuestRewardKind.NextStepIntoPlay);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 92a89bc93d52）。
        [LeagueCard("SW_091t", 64901, Version = "92a89bc93d52")]
        internal static void ConfigureStepTwo(Card card) =>
            QuestStep(card, StepThreeDbfId, "SW_091t3", QuestRewardKind.NextStepIntoPlay);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6a797abce514）。
        [LeagueCard("SW_091t3", 65160, Version = "6a797abce514")]
        internal static void ConfigureStepThree(Card card) =>
            QuestStep(card, TamsinDbfId, "SW_091t4", QuestRewardKind.CardToHand);

        private static void QuestStep(Card card, int nextDbfId, string nextId, QuestRewardKind kind)
        {
            card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(card.AssetId, RequiredDamage, kind, nextId));
            SabberStoneCore.Actions.QuestRules.RegisterDamageListener(card.AssetId, DamageStep);
            card.Power = new Power { };
        }

        // 伤害记账：只数自己英雄在自己回合受到的伤害。凑满的最后一下推进任务；
        // 推进判定了完成，就在同一个任务里补发即时的奖励（吸血，对敌方英雄 3 点）。
        private static ISimpleTask DamageStep(IPlayable listener, DamageResolvedFact fact)
        {
            if (fact.TargetId != listener.Controller.Hero.Id || fact.TurnControllerId != listener.Controller.Id)
                return null;
            bool completes = listener[GameTag.QUEST_PROGRESS] + fact.Amount >= listener[GameTag.QUEST_PROGRESS_TOTAL];
            int amount = fact.Amount;
            return new CustomTask((game, controller, source, target, stack) => {
                SabberStoneCore.Actions.QuestRules.Advance((Spell)source, amount);
                if (completes) new EffectContext(game, controller.Id, source.Id).Damage(controller.Opponent.Hero.Id, 3);
            });
        }

        /// <summary>
        /// 枯萎化身塔姆辛（SW_091t4，dbf 67547）：「战吼：在本局对战的剩余时间里，你在你的回合受到的伤害
        /// 改为伤害你的对手。」战吼把枯萎化身（SW_091t5，改向附魔）挂到玩家身上，本局有效（塔姆辛退场也不撤）。
        /// </summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5966ee993f7b）。
        [LeagueCard("SW_091t4", 67547, Version = "5966ee993f7b")]
        internal static void ConfigureTamsin(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                new EffectContext(g, c.Id, s.Id).AddPlayerEffect("SW_091t5")) };
        }

        /// <summary>
        /// 枯萎化身（SW_091t5，改向附魔）：挂在玩家身上的 PreDamage 触发。自己的英雄在自己的回合将受到生命值
        /// 伤害时（护甲吃掉的不算），把这一下改成对敌方英雄的等量伤害。护甲的近似点和邪弦琴一样：
        /// 护甲不足以吃完全部伤害时，护甲本身照扣，改向的是护甲之后的生命值伤害。
        /// </summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3390c4bd06f6）。
        [LeagueCard("SW_091t5", 67548, Version = "3390c4bd06f6")]
        internal static void ConfigureRedirect(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.PREDAMAGE) {
                TriggerSource = TriggerSource.HERO,
                FastExecution = true,
                SingleTask = new CustomTask(Redirect) } };
        }

        private static void Redirect(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var data = game.CurrentEventData;
            if (data == null || data.EventNumber <= 0 || game.CurrentPlayer != controller) return;
            int amount = data.EventNumber;
            data.EventNumber = 0;
            new EffectContext(game, controller.Id, source.Id).Damage(controller.Opponent.Hero.Id, amount);
        }
    }
}
