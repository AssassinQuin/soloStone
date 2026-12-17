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
    /// 海绵斧（MIS_101，dbf 105512）：5 费 5/1 的死亡骑士稀有武器（1 枚不洁符文，卡表行自带）。
    /// 「每当你的英雄攻击时，消耗3份残骸以获得+1耐久度。」
    /// 规则出处（Hearthstone Wiki 的 Foamrender 页，2026-12-15 下载原页读过；页面没有备注一节，补丁记录
    /// 只有 29.4.0.198933 的「Added.」；全标签带 CORPSE=1、CORPSE_SPENDER=1，Wiki mechanics 是
    ///「Increment health, Spend Corpses」）：
    /// <list type="bullet">
    /// <item>「残骸」= Corpses（死亡骑士的尸体货币）：引擎现成（Actions/CorpseRules——牌手身上的
    /// CORPSES 计数，随从死亡记账，TrySpend 消耗）。残骸没开（Game.EnableCorpses=false）时花不掉，
    /// 斧头不加耐久（冒烟局走这条路径，和 LeagueDeathknightProof 的口径一样）。</item>
    /// <item>「每当你的英雄攻击时」：武器身上的 ATTACK 触发、来源限定英雄（TriggerSource.HERO，
    /// 邪弦琴 ETC_084 的挂法），攻击提交时结算——在攻击结算消耗耐久之前：1 点耐久、恰好 3 份残骸时，
    /// 先加耐久再扣攻击的那一次，斧头不碎。</item>
    /// <item>「+1耐久度」：累加耐久基值标签（weapon[GameTag.DURABILITY] += 1；不走 Weapon.Durability
    /// 的 setter——它把基值覆写成「当前耐久+1」，武器上已累计的磨损（DAMAGE，跨攻击不清零）会被丢掉，
    /// 加不上；这把斧没有耐久附魔行，不走效果系统，DED_527e 的 Effect ADD 同样是加在基值上）。</item>
    /// </list>
    /// </summary>
    internal static class Foamrender
    {
        internal const int DbfId = 105512;

        [LeagueCard("MIS_101", DbfId, Version = "8a930b60bda4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask(Gain)
                }
            };
        }

        // 武器触发里的 source 是武器本身（邪弦琴同款）：只在斧头还装在手上时花残骸、加耐久。
        // 耐久加在基值标签上：武器上的 DAMAGE 是跨攻击累计的磨损（攻击结算 Attack.cs 里 Damage += 1，
        // 不清零），Durability 的 setter 按「当前耐久+1」覆写基值会把这笔磨损丢掉。
        private static void Gain(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Weapon weapon) || weapon != controller.Hero.Weapon || weapon.Durability <= 0) return;
            if (CorpseRules.TrySpend(controller, 3, weapon))
                weapon[GameTag.DURABILITY] = weapon[GameTag.DURABILITY] + 1;
        }
    }
}
