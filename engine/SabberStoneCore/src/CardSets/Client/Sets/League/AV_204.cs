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
    /// 裂魔者库尔特鲁斯（AV_204，dbf 66951）：6 费 30 血 5 甲的恶魔猎手传说英雄牌。卡表文本「战吼：召唤两个1/4并具有突袭的恶魔。（在本局对战中，你的英雄每攻击一次都会提升。）」
    /// 规则出处（Hearthstone Wiki 的 Kurtrus, Demon-Render 页，2026-12-13 下载原页读过；页面没有 Notes）：
    /// <list type="bullet">
    /// <item>卡面「Battlecry: Summon two 1/4 Demons with Rush. (Improved by your hero attacks this game.)」；卡表行带
    /// TAG_SCRIPT_DATA_NUM_1=1，机制标签是「Increment attack」。提升的量页面没有明文，读法是「你的英雄每攻击过一次
    /// +1 攻击」（生命值不变）：卡表的 NUM_1=1 和页外的两处文字都是这个量——TV Tropes 的英雄牌条目「summons two 1/4
    /// Demons with Rush, which have +1 Attack for each time your hero attacked this game」，Hearthpwn 卡页同（页被
    /// Cloudflare 挡住，经搜索摘录读到）。记在汇报里。</item>
    /// <item>补丁 23.0.0.135540（2022-04-05）：「Fixed a bug where Kurtrus, Demon-Render would not upgrade if the attack
    /// did not cause damage (such as attacking into a Divine Shield or a Bulwark of Azzinoth).」——没造成伤害的攻击也算；
    /// 补丁 22.2.0.130051（2022-01-25）对恶魔说的同一条。计数是 Actions/GameCountersRules.HeroAttacks，记录在引擎
    /// 提交攻击的地方（Actions/Attack.cs）。</item>
    /// <item>2022-04-08：「Fixed a bug where Kurtrus, Demon-Render counted times your hero was attacked as well as times
    /// you attacked with your hero.」——只算自己的英雄攻击过，被攻击不算（计数记在攻击方身上）。</item>
    /// </list>
    /// 满场时能召几只召几只（SummonTask 的规则：直接 SummonBlock 在满场会抛 ZoneException，先查 BoardZone.IsFull）。
    /// 战吼随从的身材在召唤之前写好（一场召唤触发会读到的应是升级后的身材，同 StarshipRules.Launch）。
    /// </summary>
    internal static class KurtrusDemonRender
    {
        internal const string HeroId = "AV_204", FuryId = "AV_204p", PowerId = "AV_204e", FelbatId = "AV_204t2";

        [LeagueCard("AV_204", 66951, Version = "ef2082665c29")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = SummonDemons };
        }

        // 战吼：召唤两只带突袭的恶魔，攻击力各加英雄攻击过的次数；满场时能召几只召几只。
        private static readonly ISimpleTask SummonDemons = new CustomTask((g, c, s, t, k) =>
        {
            int bonus = GameCountersRules.Of(c, GameCountersRules.HeroAttacks);
            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
            {
                var demon = (Minion)Entity.FromCard(c, Cards.FromId(FelbatId));
                demon.AttackDamage += bonus;   // 升级后的身材先于召唤落好
                Generic.SummonBlock(g, demon, -1, null);
            }
        });

        // 陨烬之怒（AV_204p，dbf 66952）：1 费英雄技能。「在本回合中+$a2攻击力。在一个友方随从攻击后，复原此技能。」
        // 卡面「+$a2 Attack this turn. After a friendly minion attacks, refresh this.」——$a 在技能自己的行里没有对应的
        // TAG_SCRIPT_DATA_NUM_1，+2 是文字里的数。加攻击走英雄的攻击力属性（英雄的光照通道 AuraEffects 的 ATK 对英雄
        // 不累计，索引器对非随从恒读 0，写法的出处是首席管理官奥丁 Sets/League/OdynPrimeDesignate.cs）：「本回合」由
        // AV_204e 在回合结束清掉；「复原此技能」是 Actions/HeroPowerRefreshRules.AfterFriendlyMinionAttack。
        [LeagueCard("AV_204p", 66952, Version = "ecd6f0a8593a")]
        internal static void ConfigureFury(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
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

        // 陨烬之力（AV_204e，dbf 66956）：附魔「+2 Attack this turn.」。挂在英雄身上，带多少、哪回合给的记在自己身上
        // （NUM_1、NUM_2，GetInstance 从 AddEnchantmentBlock 的两个数带入）；回合结束（双方都看，EitherTurn）在「这份
        // 攻击是这个回合给的」时扣回去并退场（写法同灰烬使者的 ManaBurn、奥丁的 TTN_811e）。回合结束触发发出时结束方
        // 还是 CurrentPlayer（Game.MainEnd 在 MainNext 换人之前），扣武器那一份再扣这份攻击，武器不写进基础值。
        [LeagueCard("AV_204e", 66956, Version = "807f9a817179")]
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
                        int weapon = g.CurrentPlayer == c ? hero.Weapon?.AttackDamage ?? 0 : 0;
                        hero.AttackDamage = hero.AttackDamage - weapon - given;
                        RemoveEnchantmentTask.Task.Process(g, c, s, t, stack);
                    })
                }
            };
        }

        // 魔蝠尖啸者（AV_204t2，dbf 67880）：3 费 1/4 恶魔，突袭。突袭的标签在定义行里（791），卡自己不用写；这里只登记。
        [LeagueCard("AV_204t2", 67880, Version = "8994913c4899")]
        internal static void ConfigureFelbat(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
