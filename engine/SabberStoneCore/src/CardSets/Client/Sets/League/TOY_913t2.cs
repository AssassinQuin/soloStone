using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 战斗邪犬（TOY_913t2，dbf 103175）：1 费 2/2 的恶魔，初版印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Battlefiend 页，2026-12-19 下载原页读过）：卡面
    /// 「After your hero attacks, gain +1 Attack.」（不带「本回合」，是永久的成长）；补丁记录
    /// 「Patch 17.0.0.44222 (2020-03-26): Added.」（上线 2 点攻击 2 点生命）、「Patch 17.0.2.45932
    /// (2020-04-20): Now has 1 attack (Down from 2).」——2 点攻击是初版值，现代印制版 BT_351 / CORE_BT_351
    /// 是 1/2；生命 2→3→2 的几次改动都晚于初版。
    /// 行为照现代兄弟 CORE_BT_351（Sets/CORE/DemonHunter/Battlefiend.cs）原样：英雄攻击后（AFTER_ATTACK、
    /// TriggerSource.HERO，只有自己人的英雄攻击）给本体挂 +1 攻击附魔 BT_351e——附魔定义在自带文件里
    /// （Effects.Attack_N(1)，永久有效），引擎标准登记已经配好它的 Power，这里只引用。
    /// </summary>
    internal static class Battlefiend
    {
        internal const int DbfId = 103175;

        [LeagueCard("TOY_913t2", DbfId, Version = "681f57005c56")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new AddEnchantmentTask("BT_351e", EntityType.SOURCE)
                }
            };
        }
    }
}
