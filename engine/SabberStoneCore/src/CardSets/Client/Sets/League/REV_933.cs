using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灌能战斧（REV_933，dbf 77311）：3 费 2/3 武器。「在你的英雄攻击后，使你受伤的随从获得+1/+2。注能（2）：改为+2/+2。」
    /// 注能同暗影之门（Actions/HandProgressRules 的 FriendlyDeaths），武器在手牌里照样数；数到 0 换成 REV_933t。
    /// 英雄攻击后的触发挂 AFTER_ATTACK、来源是英雄，写法同拍卖锤（AuctionhouseGavel）；没受伤的随从不加。
    /// </summary>
    internal static class ImbuedAxe
    {
        private static ISimpleTask BuffDamaged(int attack, int health) => ComplexTask.Create(
            new IncludeTask(EntityType.FRIENDS),
            new FilterStackTask(SelfCondition.IsDamaged),
            new ApplyEffectTask(EntityType.STACK, Effects.Attack_N(attack), Effects.Health_N(health)));

        [LeagueCard("REV_933", 77311, Version = "737dad8eab18")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
            card.HandProgress = new HandProgressDefinition("REV_933t", 2, HandProgressMode.FriendlyDeaths);
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = BuffDamaged(1, 2) }
            };
        }

        // 已注能的灌能战斧（REV_933t）：英雄攻击后，受伤的随从获得+2/+2。
        [LeagueCard("REV_933t", 83537, Version = "c35335a3279f")]
        internal static void ConfigureInfused(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = BuffDamaged(2, 2) }
            };
        }
    }
}
