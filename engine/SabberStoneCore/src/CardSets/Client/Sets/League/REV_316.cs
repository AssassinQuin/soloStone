// 活体利刃蕾茉妮雅（REV_316 + 武器本体 REV_316t + 附魔 REV_316e）单卡行为文件：随从↔武器互转带增量。
// 挂钩点：LeagueCardAttribute 自动登记；REV_316e 本树 facts 无行，运行时构造经 Cards.DeclareRuntimeDefinition 登记。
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
    /// 随从攻击结算完（AFTER_ATTACK、战斗之后）还活着，就按当时的攻血记一份快照：随从走
    /// Generic.RemoveMinionFromGame（不触发亡语、不算死亡，实体离开对局），装备武器本体 REV_316t，
    /// 快照写到武器的攻击/剩余耐久上。增益的增量随这次转换一起走：离开前把她身上附魔（AppliedEnchantments
    /// 的 Enchant 效果）的攻/血增量加总记到武器身上（私有标签 32329/32330，UseScriptTag 的读 NUM_1/NUM_2）；
    /// 移回战场时先按「武器数值 − 增量」写新随从的攻/血，再把这份增量用附魔 REV_316e（dbf 77707，
    /// 「Has the stats of Remornia」）重新挂上（行为声明在卡表实例上——快照序列化按 FromId 短路、
    /// ContinuationRegistry 键它 Power 图里的委托）。数值总量两种走法
    /// 完全一致，重挂的附魔是真实实体：沉默剥得掉、转回去还会再带一轮。近似（声明）：光照类增益（不在附魔里）
    /// 冻进武器的那一份随回场写在基础里，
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
        /// <summary>附魔的卡牌 ID：本树 facts 无任何可装载行（dbf 77707 只在零售源表），运行时构造+注册面登记。</summary>
        internal const string CarryId = "REV_316e";
        /// <summary>私有标签：随从→武器→随从路上要重挂的附魔攻/血增量（记在武器上）。</summary>
        private const GameTag CarriedAtk = (GameTag)32329;
        private const GameTag CarriedHealth = (GameTag)32330;

        [LeagueCard("REV_316", DbfId, Version = "71ecd79a96dd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // REV_316e 运行时构造（本树 facts 无行，[LeagueCard] 会因 HasCardTableRow 无行可钉而不可用）：
            // Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表——快照按 FromId 短路、ContinuationRegistry
            // 构造遍历才能键它 Power 图里的委托（TTN_842t1 漏登记的实爆先例）。
            Cards.DeclareRuntimeDefinition(CarryEnchant);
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
        [LeagueCard("REV_316t", WeaponDbfId, Version = "2b2e1306e9a7")]
        internal static void ConfigureWeapon(Card card)
        {
            card.Implemented = true;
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

        // 构造附魔（REV_316e，dbf 77707，零售卡表行「Has the stats of Remornia.」）：本树 facts 无行，
        // 按行值在本文件构造，Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表；攻/血增量走
        // NUM_1/NUM_2（初版池文件构造定义的同一形状）。league 行落地后换成正规的 [LeagueCard] 单卡文件登记。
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
            return card;
        }
    }
}
