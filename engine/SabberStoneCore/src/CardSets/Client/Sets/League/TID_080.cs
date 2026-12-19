using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 墨晕伏击者（TID_080，dbf 76261）：2 费 1/2 的盗贼普通纳迦随从，潜行随卡表，卡表文本「攻击时具有+3攻击力和免疫。」
    /// 规则出处（Hearthstone Wiki 的 Inkveil Ambusher 页，2026-12-19 下载原页读过）：卡面「Stealth. Has +3 Attack and Immune
    /// while attacking.」；页面没有备注一节，页面的标签里有 IMMUNE_WHILE_ATTACKING，补丁记录读到最后一条是
    /// Patch 29.0.0.195635（2024-03-11）竞技场解锁，行为没有改动。
    /// 「攻击时免疫」是引擎本来就认的标签（GameTag.IMMUNE_WHILE_ATTACKING，Character.IsImmune 在攻击进行中读它），
    /// 卡面自带，写在卡上（同海神 NeptulonTheTidehunter 的写法）；潜行在定义标签里（191）。
    /// 「攻击时+3攻击力」引擎没有现成的开关（AttackDamage 只读本体和光环，没有「攻击中」的加成位），照粗暴的猢狲
    /// （Sets/League/HozenRoughhouser.cs，ATTACK 在伤害结算前发）用一对触发写：ATTACK（TriggerSource.SELF）在伤害
    /// 结算前把 +3 攻击力的效果挂到自己身上，AFTER_ATTACK（挂在自己身上、只在它自己攻击后发）马上摘掉。
    /// 私有标签 32708（联赛私有标签段）当「正在加成」的标记：挂和摘各看标记，配对成对，被打断的攻击
    /// （Freezing Trap 一类把攻击取消的触发）漏掉的那次摘除由回合结束的兜底触发补上，不会在下一刀里叠起来。
    /// 效果对象是一份共享的 Effects.Attack_N(3)（ApplyTo 加、RemoveFrom 减，见 Enchants/GenericEffect）。
    /// </summary>
    internal static class InkveilAmbusher
    {
        /// <summary>「+3 攻击力在身」的私有标签（32708，联赛私有标签段）。</summary>
        private const GameTag Boosting = (GameTag)32708;

        private static readonly IEffect WhileAttacking = Effects.Attack_N(3);

        [LeagueCard("TID_080", 76261, Version = "f879e917ece2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.ATTACK) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(ApplyBoost)
                    },
                    new Trigger(TriggerType.AFTER_ATTACK) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(RemoveBoost)
                    },
                    // 兜底：攻击被打断时没有 after-attack，回合结束把没摘掉的加成摘掉。
                    new Trigger(TriggerType.TURN_END) {
                        SingleTask = new CustomTask(RemoveBoost)
                    })
            };
        }

        private static void ApplyBoost(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion m) || m[Boosting] != 0) return;
            m[Boosting] = 1;
            WhileAttacking.ApplyTo(m);
        }

        private static void RemoveBoost(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion m) || m[Boosting] == 0) return;
            m[Boosting] = 0;
            WhileAttacking.RemoveFrom(m);
        }
    }
}
