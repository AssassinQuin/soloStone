using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class KerriganQueenOfBlades
    {

        /// <summary>
        /// 毁灭跳击（SC_004hp，dbf 112847）：2 费英雄技能，多职业。卡表文本「造成$3点伤害，随机分配到所有敌人身上。
        /// （你每控制一个异虫随从都会提升！）」（「Deal $3 damage randomly split among all enemies. (Improved by Zerg
        /// minions you control!)」，Hearthstone Wiki 的 Ravage 页，2026-12-13 下载原页读过，页面没有备注）。
        /// <para>「Improved by」是「每只你控制的异虫随从 +1」：总伤害 = 3 + 异虫随从数，随机分到所有敌人。依据是负责人
        /// 2026-12-10 那一局：毁灭跳击用了四次，总伤害 5、3、3、4，当时场上的异虫随从是两只巢群虫后、零、零、一只爬行者——非
        /// 异虫的随从不加。文本的 $3 是英雄技能伤害：加上英雄的英雄技能伤害（野火 BAR_546 那一类），有「英雄技能伤害翻倍」
        /// 时翻倍，同 Actions/Generic 的 DamageCharFunc 里英雄技能那一支；不吃法术伤害。先算总量，再拆成一点的随机命中
        /// （同奥术导弹 EX1_277 的做法；死亡结算留在技能序列之外）。</para>
        /// </summary>
        [LeagueCard("SC_004hp", 112847, Version = "11391c0275e4")]
        internal static void ConfigureRavage(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                int zerg = c.BoardZone.CountInteractable(m => FamilyRules.Is(m, CardFamily.Zerg));
                int total = DamageArithmetic.Add(3 + zerg, c.Hero.HeroPowerDamage);
                if (c.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE] > 0)
                    total = DamageArithmetic.Double(total, c.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE]);
                SplitHits.Inline(g, c, s, total, OneHit(), deathProcessing: false);
            }) };
        }
    }
}
