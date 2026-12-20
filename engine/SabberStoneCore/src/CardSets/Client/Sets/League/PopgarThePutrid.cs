using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    /// 腐臭淤泥波普加（WW_091，dbf 102144）：「你的邪能法术法力值消耗减少（2）点且拥有吸血。
    /// 战吼：获取两张淤泥桶。」减费是手牌光环：邪能法术（法术学派 7）在波普加在场期间进手牌就
    /// 减 2 费，退场跟着撤。吸血不能用同一只光环给——引擎的光环效果结构（AuraEffects）对法术实体
    /// 没有关键字槽位（_data[7] 越界），所以吸血走施放触发：波普加在场时你每施放一张邪能法术，
    /// 在法术正文结算前把 LIFESTEAL 标签写到那张正在施放的法术上（HasLifeSteal 读本体标签，
    /// 以它为来源的伤害自动回血）。淤泥桶是衍生 WW_044t，两张经战吼进手牌。
    /// </summary>
    internal static class PopgarThePutrid
    {
        internal const int DbfId = 102144;

        /// <summary>邪能法术：法术学派 7（FEL），卡表标签 1635。</summary>
        internal static readonly SelfCondition FelSpell = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 7);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e684bdd448f5）。
        [LeagueCard("WW_091", 102144, Version = "e684bdd448f5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = FelSpell },
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = FelSpell,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (t != null && t.Card[GameTag.SPELL_SCHOOL] == 7) t[GameTag.LIFESTEAL] = 1;
                    }) },
                PowerTask = new AddCardTo("WW_044t", EntityType.HAND, 2) };
        }
    }

    /// <summary>
    /// 淤泥桶（WW_044t，dbf 100963）：「当这张牌被打出、弃掉或销毁时，对生命值最低的敌人造成 $4 点伤害。」
    /// 三种来源各走一条：打出走 PowerTask；弃掉、销毁照炉底燃料的写法挂触发（销毁含抽到手牌满被烧掉，
    /// 和在牌库里被毁）。「敌人」按文本取随从和英雄一起比生命值（随从只数可互动的），并列取先见的；
    /// $4 吃法强。
    /// </summary>
    internal static class BarrelOfSludge
    {
        internal const int DbfId = 100963;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 804560cc32a1）。
        [LeagueCard("WW_044t", 100963, Version = "804560cc32a1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = Burst,
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DISCARD) {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = Burst
                    },
                    new Trigger(TriggerType.CARD_DESTROYED) {
                        TriggerActivation = TriggerActivation.HAND_OR_DECK,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = Burst
                    }) };
        }

        private static readonly ISimpleTask Burst = new CustomTask((g, c, s, t, k) =>
        {
            ICharacter victim = c.Opponent.Hero;
            foreach (var minion in c.Opponent.BoardZone.Interactable)
                if (minion.Health < victim.Health) victim = minion;
            if (victim == null) return;
            new EffectContext(g, c.Id, s.Id).Damage(victim.Id, 4, spellDamage: true);
        });
    }
}
