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
    internal static partial class RemorniaLivingBlade
    {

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
    }
}
