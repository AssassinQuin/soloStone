using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 符文匕首（SCH_301，dbf 58790）：2 费 1/3 的萨满普通武器，耐久 3（耐久在卡表行 health 位）。
    /// 卡表文本「在你的英雄攻击后，在本回合中获得<b>法术伤害+1</b>。」
    /// 规则出处（Hearthstone Wiki 的 Rune Dagger 页，2026-12-20 下载原页读过）：卡面「After your hero attacks,
    /// gain Spell Damage +1 this turn.」；页面没有备注一节，改动记录只有 18.0 添加卡牌。
    /// 「法术伤害+1」记在英雄自己的 SPELLPOWER 标签上：Controller.CurrentSpellPower 把英雄的原生 SPELLPOWER
    /// 合进法术伤害（Model/Entities/Controller.cs），所以英雄标签加一、法术伤害就加一（附魔的 Enchant 效果
    /// 走不到英雄的这条读径，所以数值直写，附魔只背撤销）。
    /// 触发：英雄攻击后（AFTER_ATTACK、TriggerSource.HERO）+1，可叠；每次 +1 都给英雄挂本卡的附魔
    /// SCH_301e（「You have Spell Damage +1 this turn.」，dbf 59950，行在联赛 facts 里）：它带多少、哪回合
    /// 给的记在自己身上（NUM_1、NUM_2），回合结束（双方都看，EitherTurn）在「这份是这个回合给的」时扣回去
    /// 并退场（AV_204e 同一条写法；行的标签带一回合效果 338，附魔本身随引擎的一回合清理退场）。
    /// 附魔挂在英雄身上，匕首当回合打碎也照常撤销，没有近似。
    /// </summary>
    internal static class RuneDagger
    {
        internal const int DbfId = 58790;
        internal const string EnchantId = "SCH_301e";

        [LeagueCard("SCH_301", DbfId, Version = "f2ef3dd29eb9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new CustomTask((game, controller, source, target, stack) =>
                {
                    var hero = controller.Hero;
                    hero[GameTag.SPELLPOWER] += 1;
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, hero, 1, game.Turn);
                })
            } };
        }

        // 符文能量（SCH_301e，dbf 59950）：附魔「You have Spell Damage +1 this turn.」。挂在英雄身上，
        // 带多少、哪回合给的记在自己身上（NUM_1、NUM_2，GetInstance 从 AddEnchantmentBlock 的两个数带入）；
        // 回合结束（双方都看，EitherTurn）在「这份是这个回合给的」时扣回去并退场（AV_204e 同一条写法）。
        [LeagueCard(EnchantId, 59950, Version = "0639b6b6f079")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment buff) || !(buff.Target is Hero hero)) return;
                        int given = buff[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (given <= 0 || buff[GameTag.TAG_SCRIPT_DATA_NUM_2] != g.Turn) return;
                        buff[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        hero[GameTag.SPELLPOWER] -= given;
                        RemoveEnchantmentTask.Task.Process(g, c, s, t, stack);
                    })
                }
            };
        }
    }
}
