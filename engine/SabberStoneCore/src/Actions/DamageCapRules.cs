using System;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 「你的英雄每次只会受到 N 点伤害」（脱罪力证 REV_504、活化铠甲 LOE_119 这一类）：一处声明的机制。
    /// 卡在自己的文件里声明它（<see cref="Declare"/>）——带光环的随从在场上、未沉默时对它的主人有效，法术挂到
    /// 英雄身上的附魔在挂着的期间有效（期限由附魔自己的触发管，到点自摘）——引擎在英雄受伤害的入口
    /// （Model/Entities/Character.TakeDamage）问一次 <see cref="HeroCap"/>，把这一次伤害结算的提出伤害压到上限。
    /// <para>规则出处（Hearthstone Wiki 的 Damage 页和 Solid Alibi 页，2026-12-13 下载原页读过；社区规则书
    /// Advanced rulebook 的 Predamage Triggers 一节）：Damage 页「Animated Armor has an early priority and always
    /// triggers first, and then Bolf Ramshield and Ice Block trigger in order of play.」「Animated Armor triggers if
    /// the Damage Event has a proposed damage greater than 1, reducing the proposed damage of the Damage Event to 1.」
    /// 护甲「Heroes with Armor will have any damage deducted from their Armor before their Health: any damage beyond
    /// the character's current Armor will be deducted from their Health.」防止「Then, if the target is Immune or the
    /// Damage Event's proposed damage is 0, the Damage Event is prevented and has no other consequences.」规则书
    /// Rule DH7「Just before a Damage Event is created, Predamage triggers will queue and resolve in play order.」
    /// 「Additionally, Animated Armor has an early priority.」Rule DH7c「Animated Armor's effect is to lower the
    /// Damage Event's proposed damage to 1.」冰块的例子「If you play Ice Block and Animated Armor, your Hero is at
    /// 4 Health and your opponent deals 4 damage to your Hero, regardless of order of play, Animated Armor triggers
    /// and reduces the incoming damage to 1 before Ice Block checks for the damage being lethal (and since it isn't,
    /// it remains intact).」</para>
    /// <para>引擎里的位置（TakeDamage 的先后）：上限在护甲结算之前、PREDAMAGE 触发（冰块一类）之前压下——上限压的
    /// 是整段提出伤害，护甲从压过的数目里扣；被防止的伤害事件（圣盾、免疫、冰块）不走上限、也不消耗它。每一次伤害
    /// 结算各自是一个事件：一发 5 点只掉 1，三发各 1 点掉 3（规则场景钉在 tests/league/DamageCapProof.cs）。</para>
    /// <para>读法（页面和规则书没有明文的，写在这里）：几个上限同时在场，取最小的一个——每次结算要同时满足每一个
    /// 上限（现有两张卡都只有 N=1，多个不同上限的先后无从考）。上限只挡伤害：失去生命值、摧毁一类
    /// 「other types of harm」不进伤害路径（Damage 页：「other types of harm that can be inflicted to characters
    /// (such as destroy effects, Freeze effects and Equality) are not considered damage for game purposes」）。</para>
    /// <para>上限先于伤害转移者（Bolf Ramshield 一类，「Whenever your hero takes damage, this minion takes it
    /// instead」）：规则书的例子「If you have Animated Armor and Bolf Ramshield, regardless of order of play, your
    /// Bolf Ramshield will intercept 1 damage.」——Damage 页也写了它「always triggers first, and then Bolf Ramshield
    /// and Ice Block trigger in order of play」。所以上限照压，转移者的 PREDAMAGE 触发接走的是压过的那一下（2026-12-13
    /// 以前引擎让转移者接走整击、上限不压，这一批改掉；场景钉在 DamageCapProof）。</para>
    /// </summary>
    internal static class DamageCapRules
    {
        // 卡在自己的文件里声明「你的英雄每次只会受到 cap 点伤害」：随从（带光环的）在场上、未沉默时有效；
        // 附魔挂在英雄身上时有效，期限由附魔自己的触发（到点自摘）管。
        internal static void Declare(Card card, int cap) => card.HeroDamageCap = cap;

        // 英雄受伤害的入口问这里（Character.TakeDamage）：返回压完上限的伤害，没有在场的上限时原样返回。
        internal static int HeroCap(Hero hero, int damage)
        {
            if (hero == null || damage <= 1) return damage;
            var board = hero.Controller.BoardZone;
            int cap = 0;
            foreach (Minion minion in board.Interactable)
            {
                if (minion.Card.HeroDamageCap <= 0 || minion.IsSilenced || minion.IsDead) continue;
                cap = cap == 0 ? minion.Card.HeroDamageCap : Math.Min(cap, minion.Card.HeroDamageCap);
            }

            var enchantments = hero.AppliedEnchantments;
            if (enchantments != null)
                foreach (Enchantment enchantment in enchantments)
                {
                    if (enchantment.Card.HeroDamageCap <= 0) continue;
                    cap = cap == 0 ? enchantment.Card.HeroDamageCap : Math.Min(cap, enchantment.Card.HeroDamageCap);
                }

            return cap > 0 && damage > cap ? cap : damage;
        }
    }
}
