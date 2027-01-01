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
    internal static partial class KurtrusDemonRender
    {

        // 陨烬之怒（AV_204p，dbf 66952）：1 费英雄技能。「在本回合中+$a2攻击力。在一个友方随从攻击后，复原此技能。」
        // 卡面「+$a2 Attack this turn. After a friendly minion attacks, refresh this.」——$a 在技能自己的行里没有对应的
        // TAG_SCRIPT_DATA_NUM_1，+2 是文字里的数。加攻击走英雄的攻击力属性（英雄的光照通道 AuraEffects 的 ATK 对英雄
        // 不累计，索引器对非随从恒读 0，写法的出处是首席管理官奥丁 Sets/League/OdynPrimeDesignate.cs）：「本回合」由
        // AV_204e 在回合结束清掉；「复原此技能」是 Actions/HeroPowerRefreshRules.AfterFriendlyMinionAttack。
        [LeagueCard("AV_204p", 66952, Version = "faae80132bc8")]
        internal static void ConfigureFury(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    var hero = c.Hero;
                    int weapon = c.Game.CurrentPlayer == c ? hero.Weapon?.AttackDamage ?? 0 : 0;
                    hero.AttackDamage = hero.AttackDamage - weapon + 2;
                    Generic.AddEnchantmentBlock(g, Cards.FromId(PowerId), (IPlayable)s, hero, 2, g.Turn);
                }),
                Trigger = HeroPowerRefreshRules.AfterFriendlyMinionAttack()
            };
        }
    }
}
