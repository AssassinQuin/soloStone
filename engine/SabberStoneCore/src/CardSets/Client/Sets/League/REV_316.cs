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
    /// 活体利刃蕾茉妮雅（REV_316，dbf 77704）：7 费 5/10 的战士传说随从，突袭。「在本随从攻击后，装备它。」
    /// 规则出处（Hearthstone Wiki 的 Remornia, Living Blade 页和 Remornia, Living Blade (weapon) 页，
    /// 2026-12-20 下载原页读过）：两个页面都没有备注一节，下面的读法全部按卡面文本；页面补丁记录
    /// 36.0.0.245258（2026-06-30）「Fixed a bug where Remornia, Living Blade did not retain Mega-Windfury
    /// from Air Support」说明官方设计是随从和武器之间保留增益。
    /// 随从攻击结算完（AFTER_ATTACK、战斗之后）还活着，就按当时的攻血记一份快照：随从走
    /// Generic.RemoveMinionFromGame（不触发亡语、不算死亡，实体离开对局），装备武器本体 REV_316t，
    /// 快照写到武器的攻击/剩余耐久上。增益的增量随这次转换一起走：离开前把她身上附魔（AppliedEnchantments
    /// 的 Enchant 效果）的攻/血增量加总记到武器身上（私有标签 32329/32330，UseScriptTag 的读 NUM_1/NUM_2）；
    /// 移回战场时先按「武器数值 − 增量」写新随从的攻/血，再把这份增量用卡表附魔 REV_316e（dbf 77707，
    /// 「Has the stats of Remornia」）的构造定义重新挂上（它不进注册表——联赛 facts 没有这一行，行落地后换
    /// 正规登记）。数值总量两种走法完全一致，重挂的附魔是真实实体：沉默剥得掉、转回去还会再带一轮——这是
    /// 36.0 补丁记录的官方读法。近似（声明）：光照类增益（不在附魔里）冻进武器的那一份随回场写在基础里，
    /// 还活着的光照会再叠一遍；一回合附魔的增量同样照冻；「风怒」这类关键词条增益不在这条 carry 里
    /// （引擎没有跨实体保留词条的路）；SET/CAP 位的附魔效果不折增量。战斗里被打死（反击先到）就不装备，
    /// 照常进墓地。
    /// 武器本体（REV_316t，dbf 77705）：「在你的英雄攻击后，将这把剑移回战场。」英雄每次攻击结算完，
    /// 武器还在手上且场上有空位，就按当时的攻击/剩余耐久召一个新的蕾茉妮雅（新实体），武器走 Hero.ClearWeapon
    /// 加 Generic.LeaveTheGame 悄悄收走（不算破坏、不触发亡语）。场上满员时移不回战场：武器留着，
    /// 等下一次英雄攻击再试（声明的近似，页面没有裁定）。
    /// </summary>
    internal static class RemorniaLivingBlade
    {
        internal const int DbfId = 77704;
        internal const int WeaponDbfId = 77705;
        internal const string Id = "REV_316";
        internal const string WeaponId = "REV_316t";
        /// <summary>构造附魔的卡牌 ID：卡表行有它（dbf 77707），联赛 facts 没有这一行。</summary>
        internal const string CarryId = "REV_316e";
        /// <summary>私有标签：随从→武器→随从路上要重挂的附魔攻/血增量（记在武器上）。</summary>
        private const GameTag CarriedAtk = (GameTag)32329;
        private const GameTag CarriedHealth = (GameTag)32330;

        [LeagueCard(Id, DbfId, Version = "71ecd79a96dd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        // 攻击已经结算完（AFTER_ATTACK 在战斗之后）；反击打死的不装备，走正常死亡结算。
                        if (!(source is Minion body) || body.Zone != controller.BoardZone || body.IsDead) return;
                        var deltas = EnchantDeltas(body);
                        int atk = body.AttackDamage;
                        int health = body.Health;
                        Generic.RemoveMinionFromGame(body);
                        Weapon weapon = Entity.FromCard(controller, Cards.FromId(WeaponId)) as Weapon;
                        if (weapon == null) return;
                        weapon.AttackDamage = atk;
                        weapon.Durability = health;
                        weapon[CarriedAtk] = deltas.atk;
                        weapon[CarriedHealth] = deltas.health;
                        weapon.Card.Power?.Aura?.Activate(weapon);
                        weapon.Card.Power?.Trigger?.Activate(weapon);
                        controller.Hero.AddWeapon(weapon);
                    })
                }
            };
        }

        // 活体利刃蕾茉妮雅（武器本体）（REV_316t，dbf 77705）：7 费武器 5/10。「在你的英雄攻击后，将这把剑移回战场。」
        [LeagueCard(WeaponId, WeaponDbfId, Version = "2b2e1306e9a7")]
        internal static void ConfigureWeapon(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (!(controller.Hero.Weapon is Weapon remornia) || remornia.Card.Id != WeaponId) return;
                        // 场上满员移不回战场：武器留着，下一次英雄攻击再试（声明的近似）。
                        if (controller.BoardZone.IsFull) return;
                        int atk = remornia.AttackDamage;
                        int durability = remornia.Durability;
                        int carriedAtk = remornia[CarriedAtk];
                        int carriedHealth = remornia[CarriedHealth];
                        controller.Hero.ClearWeapon();
                        Generic.LeaveTheGame(controller, remornia);
                        var body = Entity.FromCard(controller, Cards.FromId(Id)) as Minion;
                        if (body == null) return;
                        body[GameTag.ATK] = atk - carriedAtk;             // 基础部分先落好
                        body[GameTag.HEALTH] = durability - carriedHealth;
                        Generic.SummonBlock(game, body, -1, null);
                        if (carriedAtk != 0 || carriedHealth != 0)        // 增益增量作为真实附魔重挂（36.0 官方读法）
                            Generic.AddEnchantmentBlock(game, CarryEnchant, body, body, carriedAtk, carriedHealth);
                    })
                }
            };
        }

        // 离开前把她身上附魔的攻/血增量加总（SET/CAP 之类的位运算不折；UseScriptTag 的读 NUM_1/NUM_2）。
        private static (int atk, int health) EnchantDeltas(Minion body)
        {
            int atk = 0, health = 0;
            if (body.AppliedEnchantments == null) return (0, 0);
            foreach (var enchantment in body.AppliedEnchantments)
            {
                if (!(enchantment.Card.Power?.Enchant is Enchant enchant)) continue;
                for (int i = 0; i < enchant.Effects.Length; i++)
                {
                    var effect = enchant.Effects[i];
                    if (effect.Tag != GameTag.ATK && effect.Tag != GameTag.HEALTH) continue;
                    int value = enchant.UseScriptTag
                        ? (i == 0 ? enchantment.ScriptTag1 : enchantment.ScriptTag2)
                        : effect.Value;
                    if (effect.Operator == EffectOperator.SUB) value = -value;
                    else if (effect.Operator != EffectOperator.ADD) continue;
                    if (effect.Tag == GameTag.ATK) atk += value;
                    else health += value;
                }
            }
            return (atk, health);
        }

        // 构造附魔（REV_316e，dbf 77707，卡表行「Has the stats of Remornia.」）：联赛 facts 没有这一行，
        // 在本文件里按行值构造（不挂 [LeagueCard]、不进注册表、不进任何池）；攻/血增量走 NUM_1/NUM_2
        // （初版池文件构造定义的同一形状）。行落地后换成正规登记。
        private static Card _carry;
        private static Card CarryEnchant => _carry ??= BuildCarryEnchant();

        private static Card BuildCarryEnchant()
        {
            var raw = new[] {
                new Tag(GameTag.CARDTYPE, (int)CardType.ENCHANTMENT),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, "Remornia's Will"),
                new Tag(GameTag.CARDTEXT, "Has the stats of Remornia.")
            };
            var card = new Card(CarryId, 77707, raw, new System.Collections.Generic.Dictionary<PlayReq, int>(),
                System.Array.Empty<string>(), System.Array.Empty<Tag>());
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } };
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            return card;
        }
    }
}
